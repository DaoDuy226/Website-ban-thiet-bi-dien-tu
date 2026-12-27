using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Marketing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class FlashSaleOrderPricingTests
{
    [Fact]
    public void SelectsCheapestCampaignWhenItHasEnoughRemainingForWholeLine()
    {
        var candidates = new[] { Sale(500, 3), Sale(700, 10) };

        var selected = FlashSalePricing.SelectApplicablePrice(candidates, 3);

        Assert.NotNull(selected);
        Assert.Equal(500, selected.SalePrice);
    }

    [Fact]
    public void SkipsCheapestCampaignWhenItCannotCoverWholeLine()
    {
        var candidates = new[] { Sale(500, 2), Sale(700, 3) };

        var selected = FlashSalePricing.SelectApplicablePrice(candidates, 3);

        Assert.NotNull(selected);
        Assert.Equal(700, selected.SalePrice);
    }

    [Fact]
    public void ReturnsNoCampaignWhenNoneCanCoverWholeLine()
    {
        var candidates = new[] { Sale(500, 1), Sale(700, 2) };

        var selected = FlashSalePricing.SelectApplicablePrice(candidates, 3);

        Assert.Null(selected);
    }

    [Fact]
    public void SelectsLowestPriceAmongAllCampaignsThatCanCoverWholeLine()
    {
        var candidates = new[] { Sale(700, 3), Sale(500, 5), Sale(600, 4) };

        var selected = FlashSalePricing.SelectApplicablePrice(candidates, 3);

        Assert.NotNull(selected);
        Assert.Equal(500, selected.SalePrice);
    }

    private static ActiveFlashSalePrice Sale(long price, int remaining) =>
        new(1, 2, price, remaining, DateTime.UtcNow.AddMinutes(5));

    [Fact]
    public void OrderItemFlashSaleReferenceIsOptionalIndexedAndRestrictDelete()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost;Database=MetadataOnly;User Id=unused;Password=unused;TrustServerCertificate=True")
            .Options;
        using var db = new AppDbContext(options);
        var orderItem = db.Model.FindEntityType(typeof(OrderItem))!;
        var foreignKey = Assert.Single(orderItem.GetForeignKeys(), fk =>
            fk.PrincipalEntityType.ClrType == typeof(FlashSaleItem));

        Assert.True(foreignKey.Properties.Single().IsNullable);
        Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior);
        Assert.Contains(orderItem.GetIndexes(), index =>
            index.Properties.Select(property => property.Name).SequenceEqual([nameof(OrderItem.FlashSaleItemId)]));
    }
}
