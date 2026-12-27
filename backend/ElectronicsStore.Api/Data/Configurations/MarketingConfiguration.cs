using ElectronicsStore.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ElectronicsStore.Api.Data.Configurations;

public class BannerConfiguration : IEntityTypeConfiguration<Banner>
{
    public void Configure(EntityTypeBuilder<Banner> b)
    {
        b.Property(x => x.Title).HasMaxLength(150).IsRequired();
        b.Property(x => x.Subtitle).HasMaxLength(300);
        b.Property(x => x.ImageUrl).HasMaxLength(500).IsRequired();
        b.Property(x => x.LinkUrl).HasMaxLength(500);

        // Trang chủ lọc banner đang bật rồi sắp theo SortOrder
        b.HasIndex(x => new { x.IsActive, x.SortOrder });

        b.ToTable(t => t.HasCheckConstraint("CK_Banners_Schedule",
            "[StartsAt] IS NULL OR [EndsAt] IS NULL OR [StartsAt] <= [EndsAt]"));
    }
}
