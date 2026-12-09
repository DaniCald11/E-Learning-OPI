namespace EduLearning.Domain.Commerce;

public enum OrderStatus { Pending, Paid, Failed, Cancelled, Refunded, PartiallyRefunded }

public sealed class Order
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public string? CheckoutUrl { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public string Currency { get; set; } = "MXN";
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public List<OrderItem> Items { get; set; } = [];
}

public sealed class OrderItem
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public Guid ProductVersionId { get; set; }
    public string ProductTitleSnapshot { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public string Currency { get; set; } = "MXN";
    public int Quantity { get; set; } = 1;
    public decimal DiscountAmount { get; set; }
}
