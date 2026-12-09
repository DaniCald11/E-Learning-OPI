using System.Net;
using System.Net.Http.Json;

namespace EduLearning.IntegrationTests;

internal sealed class SandboxPaymentHandler : HttpMessageHandler
{
    public Guid OrderId { get; set; }
    public string Status { get; set; } = "approved";
    public decimal Amount { get; set; } = 1200;
    public DateTime Updated { get; set; } = DateTime.UtcNow;
    public int CreatedOrders { get; private set; }
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Assert.Equal("api.mercadopago.com", request.RequestUri!.Host);
        Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
        if (request.Method == HttpMethod.Post)
        {
            var json = await request.Content!.ReadFromJsonAsync<System.Text.Json.JsonElement>(cancellationToken);
            Assert.Equal(OrderId, json.GetProperty("external_reference").GetGuid());
            Assert.Equal("/v1/orders", request.RequestUri.AbsolutePath);
            Assert.Equal("manual", json.GetProperty("processing_mode").GetString());
            Assert.Equal("1200.00", json.GetProperty("items")[0].GetProperty("unit_price").GetString());
            CreatedOrders++;
            return new(HttpStatusCode.OK) {Content = JsonContent.Create(new { id = TestId, user_id = "70", currency = "MXN", checkout_url = $"https://www.mercadopago.com.mx/checkout/v1/redirect?order_id={TestId}" })};
        }
        Assert.Equal("/v1/orders/" + TestId, request.RequestUri.AbsolutePath);
        return new(HttpStatusCode.OK) { Content = JsonContent.Create(new {
            id = TestId, user_id = "70", external_reference = OrderId,
            status = Status switch { "approved" => "processed", "pending" => "processing", _ => Status },
            status_detail = Status == "approved" ? "accredited" : Status,
            total_amount = Amount.ToString(System.Globalization.CultureInfo.InvariantCulture),
            total_paid_amount = Status == "pending" ? "0" : Amount.ToString(System.Globalization.CultureInfo.InvariantCulture),
            currency = "MXN", last_updated_date = Updated
        }) };
    }
    public string TestId => "ORDTST" + OrderId.ToString("N").ToUpperInvariant();
}
