using ElectronicsStore.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ElectronicsStore.Api.Data.Configurations;

public class FlashSaleConfiguration : IEntityTypeConfiguration<FlashSale>
{
    public void Configure(EntityTypeBuilder<FlashSale> b)
    {
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.HasIndex(x => new { x.IsActive, x.StartsAt, x.EndsAt });

        b.HasMany(x => x.Items).WithOne(x => x.FlashSale)
            .HasForeignKey(x => x.FlashSaleId).OnDelete(DeleteBehavior.Cascade);

        b.ToTable(t => t.HasCheckConstraint("CK_FlashSales_Time", "[EndsAt] > [StartsAt]"));
    }
}

public class FlashSaleItemConfiguration : IEntityTypeConfiguration<FlashSaleItem>
{
    public void Configure(EntityTypeBuilder<FlashSaleItem> b)
    {
        // Một biến thể chỉ xuất hiện một lần trong mỗi đợt
        b.HasIndex(x => new { x.FlashSaleId, x.ProductVariantId }).IsUnique();
        b.HasIndex(x => x.ProductVariantId);

        b.HasOne(x => x.ProductVariant).WithMany()
            .HasForeignKey(x => x.ProductVariantId).OnDelete(DeleteBehavior.Cascade);

        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_FlashSaleItems_SalePrice", "[SalePrice] > 0");
            t.HasCheckConstraint("CK_FlashSaleItems_Quantity", "[Quantity] > 0");
            // Chặn bán vượt số suất ngay ở database, kể cả khi nhiều người đặt cùng lúc
            t.HasCheckConstraint("CK_FlashSaleItems_SoldCount", "[SoldCount] >= 0 AND [SoldCount] <= [Quantity]");
        });
    }
}
