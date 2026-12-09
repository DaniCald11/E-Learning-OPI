using System.Security.Claims;
using System.Text.Json;
using EduLearning.Domain.Commerce;
using EduLearning.Infrastructure.Commerce;
using EduLearning.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduLearning.API.Controllers;

public sealed record CheckoutRequest(Guid OrderId);

[ApiController, Route("api/v1")]
public sealed class PaymentsController(ApplicationDbContext db, MercadoPago gateway, PaymentSettlement settlement) : ControllerBase
{
    [Authorize(Policy = "Student"), HttpPost("payments/checkout")]
    public async Task<IActionResult> Checkout(CheckoutRequest request, CancellationToken ct)
    {
        var owner = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = await db.Set<Order>().FromSqlInterpolated($"SELECT * FROM Orders WITH (UPDLOCK, ROWLOCK) WHERE Id={request.OrderId} AND UserId={owner}")
            .Include(o => o.Items).SingleOrDefaultAsync(ct);
        if (order is null) return NotFound();
        if (order.Status != OrderStatus.Pending) return Conflict();
        if (!MercadoPago.IsCheckoutUrl(order.CheckoutUrl)) order.CheckoutUrl = await gateway.Checkout(order, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(new { url = order.CheckoutUrl });
    }

    [AllowAnonymous, HttpPost("webhooks/mercadopago"), RequestSizeLimit(32768)]
    public async Task<IActionResult> Webhook([FromBody] JsonElement body, CancellationToken ct)
    {
        var id = Request.Query["data.id"].ToString();
        if (!gateway.ValidSignature(Request.Headers["x-signature"].ToString(), Request.Headers["x-request-id"].ToString(), id))
            return Unauthorized();
        if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("type", out var type) || type.ToString() != "order" ||
            !body.TryGetProperty("live_mode", out var live) || live.ValueKind != JsonValueKind.False ||
            !body.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object ||
            !data.TryGetProperty("id", out var bodyId) || bodyId.ToString() != id) return BadRequest();
        var payment = await gateway.GetOrder(id, ct);
        await settlement.Apply(payment, payment.UpdatedAtUtc.Ticks.ToString(), body.GetRawText(), ct);
        return Ok();
    }
}
