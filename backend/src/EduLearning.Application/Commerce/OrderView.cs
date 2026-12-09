using EduLearning.Domain.Commerce;

namespace EduLearning.Application.Commerce;

public sealed record OrderLineView(Guid Id, Guid ProductId, Guid ProductVersionId, string ProductTitleSnapshot,
    decimal UnitPrice, string Currency, int Quantity, decimal DiscountAmount);
public sealed record OrderView(Guid Id, OrderStatus Status, decimal Subtotal, decimal Discount, decimal Total,
    string Currency, DateTime CreatedAtUtc, DateTime? PaidAtUtc, OrderLineView[] Items)
{
    public static OrderView From(Order order) => new(order.Id, order.Status, order.Subtotal, order.Discount,
        order.Total, order.Currency, order.CreatedAtUtc, order.PaidAtUtc,
        order.Items.Select(i => new OrderLineView(i.Id, i.ProductId, i.ProductVersionId, i.ProductTitleSnapshot,
            i.UnitPrice, i.Currency, i.Quantity, i.DiscountAmount)).ToArray());
}
