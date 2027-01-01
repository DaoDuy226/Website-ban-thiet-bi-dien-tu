using ElectronicsStore.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ElectronicsStore.Api.Data.Configurations;

public class CouponConfiguration : IEntityTypeConfiguration<Coupon>
{
    public void Configure(EntityTypeBuilder<Coupon> b)
    {
        b.Property(x => x.Code).HasMaxLength(50).IsRequired();
        b.Property(x => x.Description).HasMaxLength(300);
        b.Property(x => x.DiscountType).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Coupons_Time", "[StartsAt] < [EndsAt]");
            t.HasCheckConstraint("CK_Coupons_UsedCount", "[UsedCount] >= 0");
            t.HasCheckConstraint("CK_Coupons_UsageLimit", "[UsageLimit] IS NULL OR [UsageLimit] > 0");
            t.HasCheckConstraint("CK_Coupons_UsageCountWithinLimit", "[UsageLimit] IS NULL OR [UsedCount] <= [UsageLimit]");
            t.HasCheckConstraint(
                "CK_Coupons_Discount",
                "([DiscountType] = N'FixedAmount' AND [DiscountValue] > 0) " +
                "OR ([DiscountType] = N'Percent' AND [DiscountValue] BETWEEN 1 AND 100)");
            t.HasCheckConstraint(
                "CK_Coupons_Amounts",
                "[MinOrderAmount] >= 0 AND ([MaxDiscountAmount] IS NULL OR [MaxDiscountAmount] >= 0)");
        });
    }
}

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.Property(x => x.OrderNumber).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.OrderNumber).IsUnique();

        b.Property(x => x.RecipientName).HasMaxLength(100).IsRequired();
        b.Property(x => x.Phone).HasMaxLength(20).IsRequired();
        b.Property(x => x.AddressLine).HasMaxLength(300).IsRequired();
        b.Property(x => x.Note).HasMaxLength(500);
        b.Property(x => x.CouponCode).HasMaxLength(50);
        b.Property(x => x.FreeShippingReason).HasMaxLength(30);
        b.Property(x => x.IdempotencyKey).HasMaxLength(64);

        // Lưu enum dạng chữ trong DB cho dễ đọc
        b.Property(x => x.PaymentMethod).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.OrderStatus).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.PaymentStatus).HasConversion<string>().HasMaxLength(20);

        // Lọc nhanh cho trang admin, lịch sử đơn và dashboard
        b.HasIndex(x => new { x.UserId, x.CreatedAt });
        b.HasIndex(x => x.OrderStatus);
        b.HasIndex(x => x.CreatedAt);
        b.HasIndex(x => x.PaidAt);
        // Cùng một user không được dùng lại Idempotency-Key
        b.HasIndex(x => new { x.UserId, x.IdempotencyKey })
            .IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL");

        // Không xóa user/mã giảm giá đã có đơn
        b.HasOne(x => x.User).WithMany(x => x.Orders)
            .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Coupon).WithMany()
            .HasForeignKey(x => x.CouponId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> b)
    {
        b.Property(x => x.ProductName).HasMaxLength(200).IsRequired();
        b.Property(x => x.VariantName).HasMaxLength(150).IsRequired();
        b.Property(x => x.ImageUrl).HasMaxLength(500);

        b.HasOne(x => x.Order).WithMany(x => x.Items)
            .HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        // Giữ lịch sử đơn: không cho xóa cứng sản phẩm/biến thể đã bán (chỉ ẩn bằng IsActive = false)
        b.HasOne(x => x.Product).WithMany()
            .HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Variant).WithMany()
            .HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.FlashSaleItemId);
        b.HasOne(x => x.FlashSaleItem).WithMany()
            .HasForeignKey(x => x.FlashSaleItemId).OnDelete(DeleteBehavior.Restrict);

        b.ToTable(t => t.HasCheckConstraint("CK_OrderItems_Quantity", "[Quantity] >= 1"));
    }
}

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.Property(x => x.Provider).HasMaxLength(20).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.TxnRef).HasMaxLength(64).IsRequired();
        b.Property(x => x.ProviderTransactionNo).HasMaxLength(64);
        b.Property(x => x.ResponseCode).HasMaxLength(10);
        b.Property(x => x.PaymentUrl).HasMaxLength(2000);
        b.HasIndex(x => x.TxnRef).IsUnique();
        b.Property(x => x.IsPrimary).IsRequired();
        b.HasIndex(x => new { x.OrderId, x.IsPrimary })
            .IsUnique()
            .HasFilter("[IsPrimary] = 1");
        b.HasAlternateKey(x => new { x.OrderId, x.Id })
            .HasName("AK_Payments_OrderId_Id");
        b.ToTable(t => t.HasCheckConstraint(
            "CK_Payments_PrimaryMustBeSucceeded",
            "[IsPrimary] = 0 OR [Status] = N'Succeeded'"));

        b.HasOne(x => x.Order).WithMany(x => x.Payments)
            .HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class PaymentReconciliationCaseConfiguration : IEntityTypeConfiguration<PaymentReconciliationCase>
{
    public void Configure(EntityTypeBuilder<PaymentReconciliationCase> b)
    {
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.ResolutionNote).HasMaxLength(2000);
        b.Property(x => x.ResolvedByUserId).HasMaxLength(450);
        b.HasIndex(x => x.DuplicatePaymentId).IsUnique();
        b.ToTable(t => t.HasCheckConstraint(
            "CK_PaymentReconciliationCases_DistinctPayments",
            "[DuplicatePaymentId] <> [PrimaryPaymentId]"));

        b.HasOne(x => x.DuplicatePayment)
            .WithMany(x => x.DuplicateReconciliationCases)
            .HasForeignKey(x => new { x.OrderId, x.DuplicatePaymentId })
            .HasPrincipalKey(x => new { x.OrderId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.ResolvedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(x => x.PrimaryPayment)
            .WithMany(x => x.PrimaryReconciliationCases)
            .HasForeignKey(x => new { x.OrderId, x.PrimaryPaymentId })
            .HasPrincipalKey(x => new { x.OrderId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
