using EduLearning.Application.Commerce;
using System.Security.Claims;
using EduLearning.Domain.Commerce;
using EduLearning.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduLearning.API.Controllers;

[ApiController, Authorize(Policy = "Admin"), Route("api/v1/admin")]
public sealed class AdminSalesController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet("orders")]
    public async Task<IActionResult> Orders(OrderStatus? status, int page = 1, CancellationToken ct = default)
    {
        if (page is < 1 or > 1000000) return BadRequest();
        var query = db.Set<Order>().AsNoTracking();
        if (status.HasValue) query = query.Where(o => o.Status == status);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(o => o.CreatedAtUtc).ThenBy(o => o.Id)
            .Skip((page - 1) * 20).Take(20).Include(o => o.Items).ToArrayAsync(ct);
        var owners = items.Select(order => order.UserId).Distinct().ToArray();
        var emails = await db.Users.Where(user => owners.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Email, ct);
        return Ok(new { items = items.Select(order => {
            var view = OrderView.From(order);
            return new { view.Id, buyerEmail = emails[order.UserId], view.Status, view.Total,
                view.Currency, view.Items, view.CreatedAtUtc, view.PaidAtUtc, view.Subtotal, view.Discount };
        }), total });
    }

    public sealed record RevocationRequest(string Reason);

    [HttpPost("order-items/{id:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id, RevocationRequest request, CancellationToken ct)
    {
        var reason = request.Reason?.Trim();
        if (reason is not { Length: > 0 and <= 500 }) return BadRequest();
        var adminId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var owner = await (from item in db.Set<OrderItem>() join order in db.Set<Order>() on item.OrderId equals order.Id
            where item.Id == id select (Guid?)order.UserId).SingleOrDefaultAsync(ct);
        if (owner is null) return NotFound();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await EduLearning.Infrastructure.Commerce.PaymentSettlement.LockStudent(db, owner.Value, ct);
        var changed = await db.Set<PurchaseEntitlement>().Where(e => e.OrderItemId == id && e.RevokedBy == null)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.RevokedBy, adminId)
                .SetProperty(e => e.RevocationReason, reason).SetProperty(e => e.RevokedAtUtc, DateTime.UtcNow), ct);
        if (changed == 0 && !await db.Set<PurchaseEntitlement>().AnyAsync(e => e.OrderItemId == id, ct)) return NotFound();
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    [HttpGet("payments")]
    public async Task<IActionResult> Payments(Guid? orderId, int page = 1, CancellationToken ct = default)
    {
        if (page is < 1 or > 1000000) return BadRequest();
        var query = db.Set<Payment>().AsNoTracking();
        if (orderId.HasValue) query = query.Where(p => p.OrderId == orderId);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.UpdatedAtUtc).ThenBy(p => p.ProviderPaymentId)
            .Skip((page - 1) * 20).Take(20).Select(p => new {p.ProviderPaymentId, p.OrderId, p.Status, p.Amount, p.Currency, p.Refunded}).ToArrayAsync(ct);
        return Ok(new {items, total});
    }
}
