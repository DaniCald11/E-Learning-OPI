using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EduLearning.Domain.Commerce;

public sealed class Payment
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
    [MaxLength(64)] public string ProviderPaymentId { get; set; } = "";
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
    [MaxLength(32)] public string Status { get; set; } = "";
    [Column(TypeName = "decimal(18,2)")] public decimal Amount { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal Refunded { get; set; }
    [MaxLength(3)] public string Currency { get; set; } = "";
    public DateTime UpdatedAtUtc { get; set; }
}
public sealed class PaymentWebhookEvent
{
    [Key, MaxLength(150)] public string Id { get; set; } = "";
    [MaxLength(64)] public string ProviderPaymentId { get; set; } = "";
    [MaxLength(64)] public string PayloadHash { get; set; } = "";
    public DateTime ProcessedAtUtc { get; set; }
}
public sealed class PurchaseEntitlement
{
    [Key, ForeignKey(nameof(Item))] public Guid OrderItemId { get; set; }
    public OrderItem Item { get; set; } = null!;
    public DateTime GrantedAtUtc { get; set; }
    public Guid? RevokedBy { get; set; }
    [MaxLength(500)] public string? RevocationReason { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}
public sealed class Enrollment
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid CourseId { get; set; }
    public DateTime EnrolledAtUtc { get; set; }
}
public sealed class AccessGrant
{
    public Guid OrderItemId { get; set; }
    public PurchaseEntitlement Entitlement { get; set; } = null!;
    public Guid EnrollmentId { get; set; }
    public Enrollment Enrollment { get; set; } = null!;
    public Guid CourseVersionId { get; set; }
}
