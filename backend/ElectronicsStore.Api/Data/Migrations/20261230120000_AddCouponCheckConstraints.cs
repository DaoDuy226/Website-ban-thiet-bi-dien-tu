using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElectronicsStore.Api.Data.Migrations;

/// <inheritdoc />
public partial class AddCouponCheckConstraints : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("ALTER TABLE [Coupons] WITH CHECK ADD CONSTRAINT [CK_Coupons_Time] CHECK ([StartsAt] < [EndsAt]);");
        migrationBuilder.Sql("ALTER TABLE [Coupons] WITH CHECK ADD CONSTRAINT [CK_Coupons_UsedCount] CHECK ([UsedCount] >= 0);");
        migrationBuilder.Sql("ALTER TABLE [Coupons] WITH CHECK ADD CONSTRAINT [CK_Coupons_UsageLimit] CHECK ([UsageLimit] IS NULL OR [UsageLimit] > 0);");
        migrationBuilder.Sql("ALTER TABLE [Coupons] WITH CHECK ADD CONSTRAINT [CK_Coupons_UsageCountWithinLimit] CHECK ([UsageLimit] IS NULL OR [UsedCount] <= [UsageLimit]);");
        migrationBuilder.Sql("ALTER TABLE [Coupons] WITH CHECK ADD CONSTRAINT [CK_Coupons_Discount] CHECK (([DiscountType] = N'FixedAmount' AND [DiscountValue] > 0) OR ([DiscountType] = N'Percent' AND [DiscountValue] BETWEEN 1 AND 100));");
        migrationBuilder.Sql("ALTER TABLE [Coupons] WITH CHECK ADD CONSTRAINT [CK_Coupons_Amounts] CHECK ([MinOrderAmount] >= 0 AND ([MaxDiscountAmount] IS NULL OR [MaxDiscountAmount] >= 0));");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("ALTER TABLE [Coupons] DROP CONSTRAINT [CK_Coupons_Amounts];");
        migrationBuilder.Sql("ALTER TABLE [Coupons] DROP CONSTRAINT [CK_Coupons_Discount];");
        migrationBuilder.Sql("ALTER TABLE [Coupons] DROP CONSTRAINT [CK_Coupons_UsageCountWithinLimit];");
        migrationBuilder.Sql("ALTER TABLE [Coupons] DROP CONSTRAINT [CK_Coupons_UsageLimit];");
        migrationBuilder.Sql("ALTER TABLE [Coupons] DROP CONSTRAINT [CK_Coupons_UsedCount];");
        migrationBuilder.Sql("ALTER TABLE [Coupons] DROP CONSTRAINT [CK_Coupons_Time];");
    }
}
