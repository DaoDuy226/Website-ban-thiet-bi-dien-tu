using System.Security.Claims;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Carts;
using ElectronicsStore.Api.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ElectronicsStore.Api.Tests;

[Collection(CouponSqlServerCollection.Name)]
public sealed class CartQuantitySqlIntegrationTests
{
    [CouponSqlServerFact]
    public async Task UpdateItemWorksWhenCartQuantityExceedsIntMaxValue()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, int.MaxValue);
        try
        {
            await using var db = TestDb(guard);
            var result = await Controller(db, fixture.UserId).UpdateItem(
                fixture.ItemId, new UpdateCartItemRequest { Quantity = 2 }, CancellationToken.None);

            var cart = Assert.IsType<CartDto>(Assert.IsType<OkObjectResult>(result).Value);
            Assert.Equal((long)int.MaxValue + 2, cart.TotalQuantity);
            Assert.Equal(2, cart.Items.Single(item => item.ItemId == fixture.ItemId).Quantity);
        }
        finally
        {
            await CleanupAsync(guard, fixture.UserId);
        }
    }

    [CouponSqlServerFact]
    public async Task RemoveItemWorksWhenCartQuantityExceedsIntMaxValue()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, int.MaxValue);
        try
        {
            await using var db = TestDb(guard);
            var result = await Controller(db, fixture.UserId).RemoveItem(fixture.ItemId, CancellationToken.None);

            var cart = Assert.IsType<CartDto>(Assert.IsType<OkObjectResult>(result).Value);
            Assert.Equal((long)int.MaxValue, cart.TotalQuantity);
            Assert.DoesNotContain(cart.Items, item => item.ItemId == fixture.ItemId);
        }
        finally
        {
            await CleanupAsync(guard, fixture.UserId);
        }
    }

    [CouponSqlServerFact]
    public async Task AddItemRejectsProjectedCartQuantityAboveIntMaxValue()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, int.MaxValue);
        try
        {
            await using var db = TestDb(guard);
            var result = await Controller(db, fixture.UserId).AddItem(
                new AddCartItemRequest { VariantId = fixture.VariantId, Quantity = 1 }, CancellationToken.None);

            AssertProblem(result, StatusCodes.Status400BadRequest, "VALIDATION_ERROR");
        }
        finally
        {
            await CleanupAsync(guard, fixture.UserId);
        }
    }

    [CouponSqlServerFact]
    public async Task AddItemWorksWhenProjectedCartQuantityIsValidAndStockAllowsIt()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard, 100);
        try
        {
            await using var db = TestDb(guard);
            var result = await Controller(db, fixture.UserId).AddItem(
                new AddCartItemRequest { VariantId = fixture.VariantId, Quantity = 2 }, CancellationToken.None);

            var cart = Assert.IsType<CartDto>(Assert.IsType<OkObjectResult>(result).Value);
            Assert.Equal(103, cart.TotalQuantity);
            Assert.Equal(3, cart.Items.Single(item => item.ItemId == fixture.ItemId).Quantity);
        }
        finally
        {
            await CleanupAsync(guard, fixture.UserId);
        }
    }

    private static async Task<CouponTestDatabaseGuard> VerifiedGuardAsync()
    {
        var guard = CouponTestDatabaseGuard.ReadFromEnvironment();
        await guard.VerifyDatabaseTargetAsync();
        return guard;
    }

    private static async Task<(string UserId, int ItemId, int VariantId)> SeedAsync(
        CouponTestDatabaseGuard guard,
        int otherQuantity)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var userId = $"cart-total-test-{suffix}";
        var category = new Category { Name = $"Cart test {suffix}", Slug = $"cart-cat-{suffix}" };
        var brand = new Brand { Name = $"Cart test {suffix}", Slug = $"cart-brand-{suffix}" };
        var product = new Product
        {
            Name = $"Cart test {suffix}", Slug = $"cart-product-{suffix}", Category = category, Brand = brand,
            IsActive = true
        };
        var variant = new ProductVariant
        {
            Name = "Cart test variant", Sku = $"CT-{suffix[..20]}", Price = 1, StockQuantity = 1000,
            IsActive = true, Product = product
        };
        var otherVariant = new ProductVariant
        {
            Name = "Cart test other variant", Sku = $"CO-{suffix[..20]}", Price = 1, StockQuantity = 1000,
            IsActive = true, Product = product
        };
        var user = new AppUser
        {
            Id = userId, UserName = userId, NormalizedUserName = userId.ToUpperInvariant(), FullName = "Cart test"
        };
        var cart = new Cart
        {
            User = user,
            Version = 1,
            Items =
            [
                new CartItem { Variant = variant, Quantity = 1 },
                new CartItem { Variant = otherVariant, Quantity = otherQuantity }
            ]
        };

        await using var db = TestDb(guard);
        db.AddRange(user, category, brand, product, cart);
        await db.SaveChangesAsync();
        return (userId, cart.Items.Single(item => item.VariantId == variant.Id).Id, variant.Id);
    }

    private static CartController Controller(AppDbContext db, string userId)
    {
        var controller = new CartController(db);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(AppClaimTypes.UserId, userId)], "SQL integration test"))
            }
        };
        return controller;
    }

    private static AppDbContext TestDb(CouponTestDatabaseGuard guard) => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(guard.ConnectionString.ConnectionString, sql => sql.CommandTimeout(15))
            .Options);

    private static async Task CleanupAsync(CouponTestDatabaseGuard guard, string userId)
    {
        var suffix = userId.Substring(userId.Length - 12);
        await using var db = TestDb(guard);
        await db.Carts.Where(cart => cart.UserId == userId).ExecuteDeleteAsync();
        await db.Products.Where(product => product.Slug.Contains(suffix)).ExecuteDeleteAsync();
        await db.Brands.Where(brand => brand.Slug.Contains(suffix)).ExecuteDeleteAsync();
        await db.Categories.Where(category => category.Slug.Contains(suffix)).ExecuteDeleteAsync();
        await db.Users.Where(user => user.Id == userId).ExecuteDeleteAsync();
    }

    private static void AssertProblem(IActionResult result, int statusCode, string code)
    {
        var response = Assert.IsType<ObjectResult>(result);
        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal(code, Assert.IsAssignableFrom<ProblemDetails>(response.Value).Extensions["code"]);
    }
}
