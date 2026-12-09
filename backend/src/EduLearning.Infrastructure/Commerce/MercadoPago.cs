using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EduLearning.Application.Catalog;
using EduLearning.Domain.Commerce;
using Microsoft.Extensions.Configuration;

namespace EduLearning.Infrastructure.Commerce;

public sealed record VerifiedPayment(string Id, Guid OrderId, string Status, decimal Amount, decimal Refunded, string Currency, DateTime UpdatedAtUtc);

public sealed class MercadoPago(HttpClient client, IConfiguration config)
{
    private string Required(string key) => config["MercadoPago:" + key] is { Length: > 0 } value
        ? value : throw new CatalogException("Falta configurar Mercado Pago sandbox.", 503);

    private async Task<JsonElement> Send(HttpRequestMessage request, CancellationToken ct)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Required("AccessToken"));
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new CatalogException("Mercado Pago no pudo completar la operación de prueba.", 502);
        return await response.Content.ReadFromJsonAsync<JsonElement>(ct);
    }

    public async Task<string> Checkout(Order order, CancellationToken ct)
    {
        _ = Required("WebhookSecret");
        _ = Required("SellerId");
        var result = (config["MercadoPago:ReturnBaseUrl"] ?? config["App:PublicUrl"]!).TrimEnd('/') + "/checkout/resultado?orden=" + order.Id;
        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/orders");
        request.Headers.Add("X-Idempotency-Key", order.Id.ToString());
        request.Content = JsonContent.Create(new {
            type = "online", processing_mode = "manual", external_reference = order.Id,
            total_amount = Money(order.Total),
            config = new { online = new { success_url = result, pending_url = result, failure_url = result } },
            items = order.Items.Select(i => new { title = i.ProductTitleSnapshot,
                unit_price = Money(i.UnitPrice), quantity = i.Quantity })
        });
        var json = await Send(request, ct);
        var id = json.GetProperty("id").GetString()!;
        if (!IsTestId(id) || json.GetProperty("user_id").ToString() != Required("SellerId")
            || json.GetProperty("currency").GetString() != order.Currency)
            throw new CatalogException("Verifica el vendedor y la moneda de la orden de prueba.", 422);
        var link = json.GetProperty("checkout_url").GetString();
        if (!IsCheckoutUrl(link, id))
            throw new CatalogException("Mercado Pago no devolvió un checkout de prueba válido.", 502);
        return link!;
    }

    private static string Money(decimal amount) => amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

    private static bool IsTestId(string id) => id.Length is > 6 and <= 64
        && id.StartsWith("ORDTST", StringComparison.Ordinal) && id.All(char.IsAsciiLetterOrDigit);

    public static bool IsCheckoutUrl(string? link, string? expectedId = null)
    {
        if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.Host != "www.mercadopago.com.mx" || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
            uri.AbsolutePath != "/checkout/v1/redirect") return false;
        var id = System.Web.HttpUtility.ParseQueryString(uri.Query)["order_id"];
        return id != null && IsTestId(id) && (expectedId == null || id == expectedId);
    }
    public bool ValidSignature(string signature, string requestId, string id)
    {
        if (string.IsNullOrEmpty(requestId) || requestId.Length > 128 || !IsTestId(id))
            return false;
        var fields = signature.Split(',', StringSplitOptions.TrimEntries);
        var ts = fields.FirstOrDefault(f => f.StartsWith("ts="))?[3..];
        var digest = fields.FirstOrDefault(f => f.StartsWith("v1="))?[3..];
        if (!long.TryParse(ts, out _) || digest?.Length != 64 || !digest.All(Uri.IsHexDigit)) return false;
        var manifest = $"id:{id.ToLowerInvariant()};request-id:{requestId};ts:{ts};";
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(Required("WebhookSecret")), Encoding.UTF8.GetBytes(manifest));
        return CryptographicOperations.FixedTimeEquals(expected, Convert.FromHexString(digest));
    }

    public async Task<VerifiedPayment> GetOrder(string id, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"v1/orders/{id}");
        var json = await Send(request, ct);
        if (json.GetProperty("user_id").ToString() != Required("SellerId") || json.GetProperty("id").GetString() != id ||
            !Guid.TryParse(json.GetProperty("external_reference").GetString(), out var order))
            throw new CatalogException("La orden no corresponde al vendedor de prueba.", 422);
        var amount = ReadAmount(json, "total_amount");
        var detail = json.GetProperty("status_detail").GetString();
        var status = json.GetProperty("status").GetString() switch
        {
            "processed" when detail is "accredited" or "partially_refunded" && ReadAmount(json, "total_paid_amount") == amount => "approved",
            "refunded" => "refunded",
            "charged_back" => "charged_back",
            "canceled" or "cancelled" or "expired" => "cancelled",
            "failed" => "rejected",
            "created" or "processing" or "action_required" or "at_mediation" => "pending",
            _ => throw new CatalogException("Estado de la orden sin conciliar.", 422)
        };
        decimal refunded = 0;
        if (status == "refunded") refunded = amount;
        else if (detail == "partially_refunded")
        {
            foreach (var refund in json.GetProperty("transactions").GetProperty("refunds").EnumerateArray())
                if (refund.GetProperty("status").GetString() == "processed") refunded += ReadAmount(refund, "amount");
            if (refunded <= 0) throw new CatalogException("No se pudo comprobar el reembolso parcial.", 422);
        }
        return new(id, order, status, amount, refunded, json.GetProperty("currency").GetString()!,
            json.GetProperty("last_updated_date").GetDateTimeOffset().UtcDateTime);
    }

    private static decimal ReadAmount(JsonElement json, string name) =>
        decimal.Parse(json.GetProperty(name).ToString(), System.Globalization.CultureInfo.InvariantCulture);
}
