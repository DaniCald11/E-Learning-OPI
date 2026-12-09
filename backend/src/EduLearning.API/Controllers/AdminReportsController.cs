using System.Text.Json;
using System.Text.Json.Serialization;
using EduLearning.Application.Catalog;
using EduLearning.Domain.Catalog;
using EduLearning.Domain.Commerce;
using EduLearning.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduLearning.API.Controllers;

[ApiController, Authorize(Policy = "Admin"), Route("api/v1/admin/reports")]
public sealed class AdminReportsController(ApplicationDbContext db) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [HttpGet("overview")]
    public async Task<IActionResult> Sales(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        if (from > to || to == DateOnly.MaxValue) return BadRequest();
        var start = from?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) ?? DateTime.MinValue;
        var end = to?.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) ?? DateTime.MaxValue;
        var orders = db.Set<Order>().AsNoTracking().Where(o => o.Currency == "MXN" && o.PaidAtUtc >= start && o.PaidAtUtc < end);
        // Report each order once. Only a partially refunded order needs the payment balance.
        var partials = db.Set<Payment>().Where(p => p.Status == "approved" && p.Refunded < p.Amount)
            .GroupBy(p => p.OrderId).Select(g => new { OrderId = g.Key, Refund = g.Min(p => p.Refunded) });
        var amounts = from o in orders
                      join p in partials on o.Id equals p.OrderId into balances
                      from p in balances.DefaultIfEmpty()
                      select new { Date = o.PaidAtUtc!.Value, o.Total,
                          Refund = o.Status == OrderStatus.Refunded ? o.Total :
                              o.Status == OrderStatus.PartiallyRefunded ? (decimal?)p.Refund ?? 0m : 0m };
        var months = await amounts.GroupBy(o => new { o.Date.Year, o.Date.Month }).OrderByDescending(g => g.Key.Year)
            .ThenByDescending(g => g.Key.Month).Select(g => new { g.Key.Year, g.Key.Month, orders = g.Count(),
                gross = g.Sum(o => o.Total), refunds = g.Sum(o => o.Refund), net = g.Sum(o => o.Total - o.Refund) }).ToListAsync(ct);
        var newStudents = await (from user in db.Users
                                 join membership in db.UserRoles on user.Id equals membership.UserId
                                 join role in db.Roles on membership.RoleId equals role.Id
                                 where role.Name == EduLearning.Domain.Identity.UserRoles.Student
                                     && user.CreatedAtUtc >= start && user.CreatedAtUtc < end
                                 select user.Id).CountAsync(ct);
        var completed = db.Set<LessonProgress>().Where(p => p.CompletedAt >= start && p.CompletedAt < end)
            .Select(p => p.Enrollment.UserId);
        var submitted = db.Set<QuizAttempt>().Where(a => a.SubmittedAt >= start && a.SubmittedAt < end)
            .Select(a => a.Enrollment.UserId);
        var activeStudents = await completed.Union(submitted).CountAsync(ct);
        var documentsIssued = await db.Set<IssuedDocument>().CountAsync(d => d.IssuedAtUtc >= start && d.IssuedAtUtc < end, ct);
        return Ok(new { newStudents, activeStudents, documentsIssued, orders = months.Sum(m => m.orders), gross = months.Sum(m => m.gross),
            refunds = months.Sum(m => m.refunds), net = months.Sum(m => m.net), months });
    }

    [HttpGet("progress")]
    public async Task<IActionResult> Progress(string? student, string? formation, int page = 1, CancellationToken ct = default)
    {
        if (page is < 1 or > 1000000 || student?.Length > 256 || formation?.Length > 200) return BadRequest();
        var registrations = (from right in db.Set<PurchaseEntitlement>()
            join order in db.Set<Order>() on right.Item.OrderId equals order.Id
            join user in db.Users on order.UserId equals user.Id
            join version in db.ProductVersions on right.Item.ProductVersionId equals version.Id
            where right.RevokedAtUtc == null && right.RevokedBy == null
            select new { UserId = user.Id, user.FullName, user.Email, VersionId = version.Id, version.Title }).Distinct();
        if (!string.IsNullOrWhiteSpace(student)) registrations = registrations.Where(r => r.FullName.Contains(student.Trim()) || r.Email!.Contains(student.Trim()));
        if (!string.IsNullOrWhiteSpace(formation)) registrations = registrations.Where(r => r.Title.Contains(formation.Trim()));
        var total = await registrations.CountAsync(ct);
        var rows = await registrations.OrderBy(r => r.FullName).ThenBy(r => r.UserId).ThenBy(r => r.Title).ThenBy(r => r.VersionId)
            .Skip((page - 1) * 20).Take(20).ToListAsync(ct);
        var versions = rows.Select(r => r.VersionId).Distinct().ToArray();
        var snapshots = await db.ProductVersions.Where(p => versions.Contains(p.Id)).Select(p => new { p.Id,p.SnapshotJson }).ToListAsync(ct);
        var products = snapshots.ToDictionary(p => p.Id, p => JsonSerializer.Deserialize<PublishedProduct>(p.SnapshotJson, Json)!);
        var ids = products.Values.SelectMany(p => p.Courses).Select(c => c.CourseVersionId).Distinct().ToArray();
        var courses = await db.CourseVersions.Where(v => ids.Contains(v.Id)).Select(v => new {v.Id,v.SnapshotJson}).ToListAsync(ct);
        var drafts = courses.ToDictionary(c => c.Id, c => JsonSerializer.Deserialize<CourseDraft>(c.SnapshotJson, Json)!);
        var media = drafts.Values.SelectMany(d => d.Topics).SelectMany(t => t.Modules).SelectMany(m => m.Lessons).SelectMany(l => l.MediaIds).Distinct().ToArray();
        var files = await db.MediaFiles.AsNoTracking().Where(f => media.Contains(f.Id)).ToDictionaryAsync(f => f.Id, ct);
        var owners = rows.Select(r => r.UserId).Distinct().ToArray();
        var completed = (await db.Set<LessonProgress>().AsNoTracking().Where(p => owners.Contains(p.Enrollment.UserId) && ids.Contains(p.CourseVersionId) && p.CompletedAt != null)
            .Select(p => new {p.Enrollment.UserId, Progress=p}).ToListAsync(ct)).ToLookup(x => (x.UserId,x.Progress.CourseVersionId), x => x.Progress);
        var scores = (await db.Set<QuizAttempt>().Where(a => owners.Contains(a.Enrollment.UserId) && ids.Contains(a.CourseVersionId) && a.SubmittedAt != null)
            .GroupBy(a => new {a.Enrollment.UserId,a.CourseVersionId}).Select(g => new {g.Key, Best=g.Max(a => a.Score), Count=g.Count()}).ToListAsync(ct))
            .ToDictionary(x => (x.Key.UserId,x.Key.CourseVersionId));
        var items = rows.Select(r => {
            var product = products[r.VersionId];
            var details = product.Courses.OrderBy(c => c.Position).Select(c => {
                scores.TryGetValue((r.UserId,c.CourseVersionId),out var score);
                var room = new CommerceAccessController.Classroom(c,drafts[c.CourseVersionId],Guid.Empty,
                    completed[(r.UserId,c.CourseVersionId)].ToList(), [],files);
                var required = room.Lessons.Where(l => l.IsRequired).ToArray();
                var done = required.Count(room.Finished);
                return new { c.CourseId,c.Version,c.Title,c.IsRequired, lessons=required.Length, done, best=score?.Best, attempts=score?.Count ?? 0,
                    finished=product.Type == ProductType.Workshop ? room.VideosDone && score?.Best >= 80 : required.Length > 0 && done == required.Length };
            }).ToArray();
            var mandatory = details.Where(c => c.IsRequired).ToArray();
            return new {r.UserId,r.VersionId,r.FullName,r.Email,r.Title,product.Version, product.Type, courses=details,
                finished=(bool?)(product.Type == ProductType.CertificationProgram ? null : mandatory.Length > 0 && mandatory.All(c => c.finished))};
        });
        return Ok(new {items,total,page,pageSize=20});
    }
}
