using System.Security.Cryptography;
using System.Text;
using EduLearning.Application.Catalog;
using EduLearning.Domain.Commerce;
using EduLearning.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduLearning.Infrastructure.Commerce;

public sealed class PaymentSettlement(ApplicationDbContext db)
{
    public static async Task LockStudent(ApplicationDbContext db, Guid owner, CancellationToken ct)
    {
        var resource = "commerce/student/" + owner;
        await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r = sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r < 0 THROW 51000, 'Commerce lock timed out', 1;", ct);
    }

    public async Task Apply(VerifiedPayment update, string eventId, string body, CancellationToken ct)
    {
        var owner = await db.Set<Order>().Where(o => o.Id == update.OrderId).Select(o => (Guid?)o.UserId).SingleOrDefaultAsync(ct);
        if (owner is null) throw new CatalogException("Orden desconocida.", 422);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Serialize purchases for one student, including overlapping courses in separate orders.
        await LockStudent(db, owner.Value, ct);
        var order = await db.Set<Order>().Include(o => o.Items).SingleAsync(o => o.Id == update.OrderId, ct);
        if (!MercadoPago.IsCheckoutUrl(order.CheckoutUrl, update.Id)) throw new CatalogException("La referencia de checkout no coincide.", 422);
        if (order.Currency != update.Currency || order.Total != update.Amount || update.Refunded < 0 || update.Refunded > update.Amount)
            throw new CatalogException("El importe o la moneda no coincide con la orden.", 422);

        var key = $"{update.Id}/{eventId}";
        var payments = await db.Set<Payment>().Where(p => p.OrderId == order.Id).ToListAsync(ct);
        var payment = payments.SingleOrDefault(p => p.ProviderPaymentId == update.Id);
        if (payment == null)
        {
            payment = new Payment { ProviderPaymentId = update.Id, OrderId = order.Id };
            payments.Add(payment);
            db.Add(payment);
        }
        if (!await db.Set<PaymentWebhookEvent>().AnyAsync(e => e.Id == key, ct))
            db.Add(new PaymentWebhookEvent { Id = key, ProviderPaymentId = update.Id,
                PayloadHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))), ProcessedAtUtc = DateTime.UtcNow });

        if (payment.UpdatedAtUtc <= update.UpdatedAtUtc && payment.Status is not ("refunded" or "charged_back"))
        {
            payment.UpdatedAtUtc = update.UpdatedAtUtc;
            payment.Status = update.Status;
            payment.Amount = update.Amount;
            payment.Refunded = update.Refunded;
            payment.Currency = update.Currency;
        }
        static bool Approved(Payment p) => p.Status == "approved" && (p.Refunded == 0 || p.Refunded < p.Amount);
        var active = payments.Any(Approved);
        order.Status = payments.Any(p => Approved(p) && p.Refunded == 0) ? OrderStatus.Paid :
            active ? OrderStatus.PartiallyRefunded :
            payments.Any(p => p.Status is "refunded" or "charged_back" || p.Refunded > 0) ? OrderStatus.Refunded :
            payments.Any(p => p.Status is "pending" or "in_process" or "authorized") ? OrderStatus.Pending :
            payments.All(p => p.Status == "cancelled") ? OrderStatus.Cancelled : OrderStatus.Failed;
        if (active) order.PaidAtUtc ??= update.UpdatedAtUtc;
        var ids = order.Items.Select(i => i.Id).ToArray();
        var rights = await db.Set<PurchaseEntitlement>().Where(e => ids.Contains(e.OrderItemId)).ToDictionaryAsync(e => e.OrderItemId, ct);
        var enrollments = await db.Set<Enrollment>().Where(e => e.UserId == owner).ToDictionaryAsync(e => e.CourseId, ct);
        foreach (var item in order.Items)
        {
            if (rights.TryGetValue(item.Id, out var existing))
            {
                if (existing.RevokedBy.HasValue) continue;
                if (active) existing.RevokedAtUtc = null;
                else existing.RevokedAtUtc ??= DateTime.UtcNow;
                continue;
            }
            if (!active) continue;
            db.Add(new PurchaseEntitlement { OrderItemId = item.Id, GrantedAtUtc = DateTime.UtcNow });
            var courses = await (from link in db.ProductVersionCourses
                join version in db.CourseVersions on link.CourseVersionId equals version.Id
                where link.ProductVersionId == item.ProductVersionId
                select new { version.CourseId, version.Id }).ToListAsync(ct);
            foreach (var course in courses)
            {
                if (!enrollments.TryGetValue(course.CourseId, out var enrollment))
                {
                    enrollment = new Enrollment { UserId = order.UserId, CourseId = course.CourseId, EnrolledAtUtc = DateTime.UtcNow };
                    db.Add(enrollment);
                    enrollments.Add(course.CourseId, enrollment);
                }
                db.Add(new AccessGrant { OrderItemId = item.Id, Enrollment = enrollment, CourseVersionId = course.Id });
            }
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
