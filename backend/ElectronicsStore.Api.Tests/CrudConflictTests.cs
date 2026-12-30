using System.ComponentModel.DataAnnotations;
using System.Reflection;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Dtos.Marketing;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Catalog;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ElectronicsStore.Api.Tests;

/// <summary>Đổi lỗi ràng buộc DB sang đúng mã, chặn vòng lặp danh mục, giới hạn giá.</summary>
public sealed class CrudConflictTests
{
    private const string DuplicateReview =
        "Cannot insert duplicate key row in object 'dbo.Reviews' with unique index 'IX_Reviews_ProductId_UserId'. The duplicate key value is (1, abc).";
    private const string MissingProduct =
        "The INSERT statement conflicted with the FOREIGN KEY constraint \"FK_Reviews_Products_ProductId\". The conflict occurred in database \"Shop\", table \"dbo.Products\", column 'Id'.";

    [Theory]
    [InlineData(2601, DuplicateReview, DbErrors.ReviewUnique, true)]
    [InlineData(2627, DuplicateReview, DbErrors.ReviewUnique, true)]
    [InlineData(547, MissingProduct, DbErrors.ReviewProduct, true)]
    // Sản phẩm bị xóa không được báo thành "đã đánh giá"
    [InlineData(547, MissingProduct, DbErrors.ReviewUnique, false)]
    [InlineData(2601, DuplicateReview, DbErrors.WishlistUnique, false)]
    // Timeout, deadlock không phải lỗi ràng buộc
    [InlineData(-2, "Execution Timeout Expired. IX_Reviews_ProductId_UserId", DbErrors.ReviewUnique, false)]
    [InlineData(1205, "Transaction was deadlocked", DbErrors.ReviewUnique, false)]
    public void OnlyTheNamedConstraintIsRecognized(int number, string message, string constraint, bool expected) =>
        Assert.Equal(expected, DbErrors.IsConstraintError(number, message, constraint));

    [Fact]
    public void OtherExceptionsAreNotConflicts()
    {
        var error = new DbUpdateException("save failed", new TimeoutException(DbErrors.ReviewUnique));

        Assert.False(DbErrors.Violates(error, DbErrors.ReviewUnique));
    }

    [Fact]
    public void EveryConstraintNameExistsInTheModel()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=unused;Database=unused").Options;
        using var db = new AppDbContext(options);
        var names = db.Model.GetEntityTypes()
            .SelectMany(e => e.GetIndexes().Select(i => i.GetDatabaseName())
                .Concat(e.GetForeignKeys().Select(f => f.GetConstraintName())))
            .ToList();

        var constants = typeof(DbErrors).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();

        Assert.NotEmpty(constants);
        Assert.All(constants, name => Assert.Contains(name, names));
    }

    [Theory]
    [InlineData(1, 1, true)]    // chính nó
    [InlineData(1, 3, true)]    // cháu của mình
    [InlineData(3, 4, false)]   // nhánh khác
    [InlineData(2, 4, false)]
    public void CategoryCannotMoveUnderItsOwnDescendant(int categoryId, int parentId, bool expected)
    {
        // 1 → 2 → 3, và 4 đứng riêng
        var parents = new Dictionary<int, int?> { [1] = null, [2] = 1, [3] = 2, [4] = null };

        Assert.Equal(expected, CategoryTree.WouldCreateCycle(parents, categoryId, parentId));
    }

    [Fact]
    public void ExistingCycleDoesNotHang()
    {
        var parents = new Dictionary<int, int?> { [1] = 2, [2] = 1, [3] = null };

        Assert.True(CategoryTree.WouldCreateCycle(parents, 3, 1));
    }

    [Theory]
    [InlineData(PriceLimits.Max, true)]
    [InlineData(PriceLimits.Max + 1, false)]
    [InlineData(-1, false)]
    public void VariantPriceHasLimits(long price, bool expected) =>
        Assert.Equal(expected, IsValid(new AdminVariantRequest { Name = "128 GB", Sku = "SKU-1", Price = price }));

    [Theory]
    [InlineData(1, true)]
    [InlineData(PriceLimits.Max, true)]
    [InlineData(PriceLimits.Max + 1, false)]
    [InlineData(0, false)]
    public void FlashSalePriceHasLimits(long price, bool expected)
    {
        Assert.Equal(expected, IsValid(new FlashSaleItemInput { VariantId = 1, SalePrice = price, Quantity = 1 }));
        Assert.Equal(expected, IsValid(new UpdateFlashSaleItemRequest { SalePrice = price, Quantity = 1 }));
    }

    [Theory]
    [InlineData(100, 90, false)]
    [InlineData(90, 90, true)]
    [InlineData(80, 90, true)]
    public void TurningOnSaleRejectsPriceNotBelowBasePrice(long basePrice, long salePrice, bool invalid)
    {
        var variant = new ProductVariant { Id = 1, Price = basePrice };
        var sale = new FlashSale { Items = [new FlashSaleItem { SalePrice = salePrice, ProductVariant = variant }] };

        Assert.Equal(invalid, AdminFlashSalesController.FindInvalidPrice(sale) is not null);
    }

    private static bool IsValid(object request) =>
        Validator.TryValidateObject(request, new ValidationContext(request), null, validateAllProperties: true);
}
