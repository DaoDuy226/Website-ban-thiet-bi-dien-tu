using ElectronicsStore.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ElectronicsStore.Api.Data.Configurations;

public sealed class LoyaltyConfiguration :
    IEntityTypeConfiguration<SpinWheelPrize>,
    IEntityTypeConfiguration<UserSpinLog>,
    IEntityTypeConfiguration<UserClaimedCoupon>
{
    internal const string DailySpinIndex = "IX_UserSpinLogs_UserId_SpinDateVn";

    public void Configure(EntityTypeBuilder<SpinWheelPrize> builder)
    {
        builder.ToTable(table => table.HasCheckConstraint("CK_SpinWheelPrizes_Weight", "[Weight] > 0"));
        builder.Property(prize => prize.Label).HasMaxLength(100);
        builder.Property(prize => prize.ColorHex).HasMaxLength(16);
        builder.HasOne(prize => prize.Coupon).WithMany()
            .HasForeignKey(prize => prize.CouponId).OnDelete(DeleteBehavior.SetNull);

        builder.HasData(DefaultPrizes());
    }

    internal static SpinWheelPrize[] DefaultPrizes()
    {
        // Coupon IDs are installation-specific and are resolved by the Development seeder.
        var colors = new[] { "#2563EB", "#0F766E", "#7C3AED", "#B45309", "#BE185D", "#4338CA" };
        return colors.Select((color, index) => new SpinWheelPrize
        {
            Id = index + 1,
            Label = "Chúc bạn may mắn lần sau",
            Weight = 1,
            ColorHex = color,
            SortOrder = index,
            IsActive = true
        }).ToArray();
    }

    public void Configure(EntityTypeBuilder<UserSpinLog> builder)
    {
        builder.HasIndex(log => new { log.UserId, log.SpinDateVn }).IsUnique()
            .HasDatabaseName(DailySpinIndex);
        builder.Property(log => log.SpinDateVn).HasColumnType("date");
        builder.Property(log => log.CouponCode).HasMaxLength(50);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(log => log.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<SpinWheelPrize>().WithMany().HasForeignKey(log => log.PrizeId)
            .OnDelete(DeleteBehavior.Restrict);
        // CouponId and CouponCode are snapshots, so deleting a coupon leaves spin history intact.
    }

    public void Configure(EntityTypeBuilder<UserClaimedCoupon> builder)
    {
        builder.Property(claim => claim.Source).HasMaxLength(30);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(claim => claim.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(claim => claim.Coupon).WithMany().HasForeignKey(claim => claim.CouponId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(claim => new { claim.UserId, claim.ClaimedAt });
    }
}
