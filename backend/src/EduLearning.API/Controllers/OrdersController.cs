using EduLearning.Application.Commerce;
using System.Security.Claims;
using EduLearning.Domain.Commerce;
using EduLearning.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduLearning.API.Controllers;

public sealed record CreateOrderRequest(Guid[] ProductIds);

[ApiController, Route("api/v1/orders"), Authorize(Policy = "Student")]
public sealed class OrdersController(ApplicationDbContext db) : ControllerBase
{
    private Guid StudentId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpPost]
    public async Task<IActionResult> Create(CreateOrderRequest request, CancellationToken ct)
    {
        var ids = request.ProductIds;
        if (ids is not { Length: > 0 } || ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length)
            return Problem(statusCode: 400, title: "Selecciona productos distintos para la orden.");

        var items = await db.PublishedProducts().Where(v => ids.Contains(v.ProductId))
            .Select(v => new OrderItem
            {
                ProductId = v.ProductId, ProductVersionId = v.Id,
                ProductTitleSnapshot = v.Title, UnitPrice = v.Price
            }).ToListAsync(ct);
        if (items.Count != ids.Length)
            return Problem(statusCode: 409, title: "Algún producto ya no está disponible.");

        var total = items.Sum(i => i.UnitPrice);
        var order = new Order
        {
            UserId = StudentId, Items = items, CreatedAtUtc = DateTime.UtcNow,
            Subtotal = total, Total = total
        };
        db.Add(order);
        await db.SaveChangesAsync(ct);
        return StatusCode(201, OrderView.From(order));
    }

    [HttpGet("mine")]
    public async Task<IActionResult> Mine(int page = 1, int pageSize = 20, Guid? orderId = null, CancellationToken ct = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest();
        var orders = db.Set<Order>().AsNoTracking().Where(o => o.UserId == StudentId);
        if (orderId.HasValue) orders = orders.Where(o => o.Id == orderId);
        var total = await orders.CountAsync(ct);
        var items = await orders.OrderByDescending(o => o.CreatedAtUtc).ThenBy(o => o.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).Include(o => o.Items).ToListAsync(ct);
        return Ok(new { items = items.Select(OrderView.From), total, page, pageSize });
    }
}
