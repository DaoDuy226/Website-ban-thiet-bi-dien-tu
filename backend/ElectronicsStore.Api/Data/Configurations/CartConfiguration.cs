using ElectronicsStore.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ElectronicsStore.Api.Data.Configurations;

public class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> b)
    {
        // Mỗi user một giỏ
        b.HasIndex(x => x.UserId).IsUnique();
        b.HasOne(x => x.User).WithOne(x => x.Cart)
            .HasForeignKey<Cart>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);

        // Version dùng làm khóa chống ghi đè khi 2 request sửa giỏ cùng lúc
        b.Property(x => x.Version).IsConcurrencyToken();
    }
}

public class CartItemConfiguration : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> b)
    {
        // Một biến thể chỉ xuất hiện một lần trong giỏ
        b.HasIndex(x => new { x.CartId, x.VariantId }).IsUnique();

        b.HasOne(x => x.Cart).WithMany(x => x.Items)
            .HasForeignKey(x => x.CartId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Variant).WithMany()
            .HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Cascade);

        b.ToTable(t => t.HasCheckConstraint("CK_CartItems_Quantity", "[Quantity] >= 1"));
    }
}
