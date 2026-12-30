using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Admin;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Dtos.Coupons;
using ElectronicsStore.Api.Services.Orders;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class AdminPaginationValidationTests
{
    [Fact]
    public void SkipOffsetUsesLongArithmeticAndAcceptsRepresentableBoundaries()
    {
        Assert.True(AdminPaginationOffset.TryGetSkipOffset(3, 20, out var normalOffset));
        Assert.Equal(40, normalOffset);

        Assert.True(AdminPaginationOffset.TryGetSkipOffset(2, int.MaxValue, out var maximumOffset));
        Assert.Equal(int.MaxValue, maximumOffset);

        Assert.False(AdminPaginationOffset.TryGetSkipOffset(int.MaxValue, 100, out _));
        Assert.False(AdminPaginationOffset.TryGetSkipOffset(21_474_838, 100, out _));
        Assert.False(AdminPaginationOffset.TryGetSkipOffset(0, 20, out _));
        Assert.False(AdminPaginationOffset.TryGetSkipOffset(1, 0, out _));
    }

    [Fact]
    public async Task AdminProductsUsersAndOrdersRejectOverflowOffsetsBeforeDatabaseQueries()
    {
        await using var db = TestDb();

        var products = await new AdminProductsController(db, imageRefs: null!).GetList(
            new AdminProductQuery { Page = int.MaxValue, PageSize = 100 }, CancellationToken.None);
        AssertValidationError(products.Result);

        var users = await new AdminUsersController(db, userManager: null!).GetList(
            new AdminUserQuery { Page = int.MaxValue, PageSize = 100 }, CancellationToken.None);
        AssertValidationError(users.Result);

        var orders = await new AdminOrdersController(db, orderLifecycle: null!).GetList(
            new AdminOrderQuery { Page = int.MaxValue, PageSize = 100 }, CancellationToken.None);
        AssertValidationError(orders.Result);
    }

    [Fact]
    public async Task AdminCouponsRejectsUnrepresentableOffsetInsteadOfCappingAndQuerying()
    {
        await using var db = TestDb();
        var result = await new AdminCouponsController(db).List(
            int.MaxValue, 100, search: null, isActive: null, validity: null, CancellationToken.None);

        AssertValidationError(result.Result);
    }

    [Fact]
    public async Task AdminListEndpointsAcceptOrdinaryPaginationValues()
    {
        var cancelled = new CancellationToken(canceled: true);

        await using (var db = TestDb())
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                new AdminProductsController(db, imageRefs: null!).GetList(
                    new AdminProductQuery { Page = 3, PageSize = 20 }, cancelled));
        }

        await using (var db = TestDb())
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                new AdminUsersController(db, userManager: null!).GetList(
                    new AdminUserQuery { Page = 3, PageSize = 20 }, cancelled));
        }

        await using (var db = TestDb())
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                new AdminOrdersController(db, orderLifecycle: null!).GetList(
                    new AdminOrderQuery { Page = 3, PageSize = 20 }, cancelled));
        }

        await using (var db = TestDb())
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                new AdminCouponsController(db).List(
                    3, 20, search: null, isActive: null, validity: null, ct: cancelled));
        }
    }

    private static AppDbContext TestDb() => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost;Database=unused;Integrated Security=True;Encrypt=True;TrustServerCertificate=False")
            .Options);

    private static void AssertValidationError(IActionResult? result)
    {
        var response = Assert.IsType<ObjectResult>(result);
        Assert.Equal(400, response.StatusCode);
        Assert.Equal("VALIDATION_ERROR", Assert.IsAssignableFrom<ProblemDetails>(response.Value).Extensions["code"]);
    }
}
