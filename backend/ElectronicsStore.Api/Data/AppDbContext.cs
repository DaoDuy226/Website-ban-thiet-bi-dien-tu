using ElectronicsStore.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<SpinWheelPrize> SpinWheelPrizes => Set<SpinWheelPrize>();
    public DbSet<UserSpinLog> UserSpinLogs => Set<UserSpinLog>();
    public DbSet<UserClaimedCoupon> UserClaimedCoupons => Set<UserClaimedCoupon>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentReconciliationCase> PaymentReconciliationCases => Set<PaymentReconciliationCase>();
    public DbSet<CancelledOrderPaymentReconciliation> CancelledOrderPaymentReconciliations => Set<CancelledOrderPaymentReconciliation>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<WishlistItem> WishlistItems => Set<WishlistItem>();
    public DbSet<FlashSale> FlashSales => Set<FlashSale>();
    public DbSet<FlashSaleItem> FlashSaleItems => Set<FlashSaleItem>();
    public DbSet<Banner> Banners => Set<Banner>();

    // Áp dụng cho mọi cột DateTime và DateTime? của tất cả các bảng (xem UtcDateTimeConverter)
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Bắt buộc gọi base trước để tạo các bảng của Identity (AspNetUsers, AspNetRoles...)
        base.OnModelCreating(builder);

        // Tự nạp mọi class cấu hình trong thư mục Data/Configurations
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        SeedData(builder);
    }

    // Dữ liệu mẫu ban đầu. Id và ConcurrencyStamp cố định để migration không bị sinh lại mỗi lần.
    private static void SeedData(ModelBuilder builder)
    {
        builder.Entity<IdentityRole>().HasData(
            new IdentityRole { Id = "a1b2c3d4-0001-0000-0000-000000000001", Name = AppRoles.Admin, NormalizedName = "ADMIN", ConcurrencyStamp = "role-admin" },
            new IdentityRole { Id = "a1b2c3d4-0002-0000-0000-000000000002", Name = AppRoles.Customer, NormalizedName = "CUSTOMER", ConcurrencyStamp = "role-customer" },
            new IdentityRole { Id = "a1b2c3d4-0003-0000-0000-000000000003", Name = AppRoles.Marketing, NormalizedName = "MARKETING", ConcurrencyStamp = "role-marketing" });

        builder.Entity<Category>().HasData(
            new Category { Id = 1, Name = "Điện thoại", Slug = "dien-thoai" },
            new Category { Id = 2, Name = "Laptop", Slug = "laptop" },
            new Category { Id = 3, Name = "Máy tính bảng", Slug = "may-tinh-bang" },
            new Category { Id = 4, Name = "Đồng hồ thông minh", Slug = "dong-ho-thong-minh" },
            new Category { Id = 5, Name = "Phụ kiện", Slug = "phu-kien" });

        builder.Entity<Brand>().HasData(
            new Brand { Id = 1, Name = "Apple", Slug = "apple" },
            new Brand { Id = 2, Name = "Samsung", Slug = "samsung" },
            new Brand { Id = 3, Name = "Xiaomi", Slug = "xiaomi" },
            new Brand { Id = 4, Name = "ASUS", Slug = "asus" },
            new Brand { Id = 5, Name = "Dell", Slug = "dell" });
    }
}
