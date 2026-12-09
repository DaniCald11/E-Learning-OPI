using EduLearning.Domain.Catalog;
using EduLearning.Domain.Commerce;
using EduLearning.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduLearning.Infrastructure.Persistence;

internal static class CommerceModel
{
    internal static void ConfigureOrders(this ModelBuilder builder)
    {
        builder.Entity<Payment>().ToTable("Payments");
        builder.Entity<PaymentWebhookEvent>().ToTable("PaymentWebhookEvents");
        builder.Entity<PurchaseEntitlement>().ToTable("PurchaseEntitlements");
        builder.Entity<Enrollment>().ToTable("Enrollments").HasIndex(x => new { x.UserId, x.CourseId }).IsUnique();
        builder.Entity<Enrollment>().HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Enrollment>().HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<AccessGrant>().ToTable("AccessGrants").HasKey(x => new { x.OrderItemId, x.EnrollmentId });
        builder.Entity<AccessGrant>().HasOne(x => x.Entitlement).WithMany().HasForeignKey(x => x.OrderItemId);
        builder.Entity<AccessGrant>().HasOne<CourseVersion>().WithMany().HasForeignKey(x => x.CourseVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Order>(e =>
        {
            e.ToTable("Orders");
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.Property(x => x.Subtotal).HasPrecision(18, 2);
            e.Property(x => x.Discount).HasPrecision(18, 2);
            e.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.OrderId);
        });
        builder.Entity<OrderItem>(e =>
        {
            e.ToTable("OrderItems", table => table.HasCheckConstraint("CK_OrderItems_Quantity", "[Quantity] = 1"));
            e.HasIndex(x => new { x.OrderId, x.ProductId }).IsUnique();
            e.HasOne<ProductVersion>().WithMany().HasForeignKey(x => x.ProductVersionId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.ProductTitleSnapshot).HasMaxLength(200);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.Property(x => x.DiscountAmount).HasPrecision(18, 2);
        });
    }
}
