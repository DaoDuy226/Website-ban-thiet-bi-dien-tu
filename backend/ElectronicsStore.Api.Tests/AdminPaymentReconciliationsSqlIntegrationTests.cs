using System.Security.Claims;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Admin;
using ElectronicsStore.Api.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ElectronicsStore.Api.Tests;

[Collection(CouponSqlServerCollection.Name)]
public sealed class AdminPaymentReconciliationsSqlIntegrationTests
{
    [CouponSqlServerFact]
    public async Task ListsFilterAndResolveBothReconciliationTypesWithoutOverwritingAuditData()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard);
        try
        {
            await using var db = CreateContext(guard);
            var controller = NewController(db, fixture.UserId);

            var paymentResolved = await controller.ResolvePaymentCase(fixture.PaymentCaseId,
                new("  matched duplicate payment  "), CancellationToken.None);
            var cancelledResolved = await controller.ResolveCancelledPaymentCase(fixture.CancelledCaseId,
                new("reviewed late payment"), CancellationToken.None);
            Assert.IsType<NoContentResult>(paymentResolved);
            Assert.IsType<NoContentResult>(cancelledResolved);

            var paymentList = await controller.ListPaymentCases(1, 20, "resolved", CancellationToken.None);
            var paymentPage = Assert.IsType<AdminPaymentReconciliationPageDto<AdminPaymentReconciliationDto>>(
                Assert.IsType<OkObjectResult>(paymentList.Result).Value);
            Assert.Equal(1, paymentPage.TotalCount);
            var pendingPaymentList = await controller.ListPaymentCases(1, 1, "pendingReview", CancellationToken.None);
            var pendingPaymentPage = Assert.IsType<AdminPaymentReconciliationPageDto<AdminPaymentReconciliationDto>>(
                Assert.IsType<OkObjectResult>(pendingPaymentList.Result).Value);
            Assert.Equal(0, pendingPaymentPage.TotalCount);
            var paymentDetail = await controller.GetPaymentCase(fixture.PaymentCaseId, CancellationToken.None);
            var paymentDto = Assert.IsType<OkObjectResult>(paymentDetail.Result).Value as AdminPaymentReconciliationDto;
            Assert.NotNull(paymentDto);
            Assert.Equal(fixture.OrderNumber, paymentDto.OrderNumber);
            Assert.Equal("resolved", paymentDto.Status);
            Assert.Equal("matched duplicate payment", paymentDto.ResolutionNote);
            Assert.Equal(fixture.UserId, paymentDto.ResolvedByUserId);
            Assert.NotNull(paymentDto.ResolvedAt);
            Assert.Equal(fixture.PrimaryPaymentId, paymentDto.PrimaryPayment.Id);
            Assert.Equal(fixture.DuplicatePaymentId, paymentDto.DuplicatePayment.Id);
            Assert.Equal("vnpay", paymentDto.PrimaryPayment.Provider);

            var cancelledList = await controller.ListCancelledPaymentCases(1, 20, "resolved", CancellationToken.None);
            var cancelledPage = Assert.IsType<AdminPaymentReconciliationPageDto<AdminCancelledPaymentReconciliationDto>>(
                Assert.IsType<OkObjectResult>(cancelledList.Result).Value);
            Assert.Equal(1, cancelledPage.TotalCount);
            var cancelledDetail = await controller.GetCancelledPaymentCase(fixture.CancelledCaseId, CancellationToken.None);
            var cancelledDto = Assert.IsType<OkObjectResult>(cancelledDetail.Result).Value as AdminCancelledPaymentReconciliationDto;
            Assert.NotNull(cancelledDto);
            Assert.Equal(fixture.OrderNumber, cancelledDto.OrderNumber);
            Assert.Equal("resolved", cancelledDto.Status);
            Assert.Equal("reviewed late payment", cancelledDto.ResolutionNote);
            Assert.Equal(fixture.UserId, cancelledDto.ResolvedByUserId);
            Assert.NotNull(cancelledDto.ResolvedAt);
            Assert.Equal(fixture.CancelledPaymentId, cancelledDto.Payment.Id);
            var pendingCancelledList = await controller.ListCancelledPaymentCases(1, 1, "pendingReview", CancellationToken.None);
            var pendingCancelledPage = Assert.IsType<AdminPaymentReconciliationPageDto<AdminCancelledPaymentReconciliationDto>>(
                Assert.IsType<OkObjectResult>(pendingCancelledList.Result).Value);
            Assert.Equal(0, pendingCancelledPage.TotalCount);

            var secondResolve = await controller.ResolvePaymentCase(fixture.PaymentCaseId,
                new("must not overwrite"), CancellationToken.None);
            AssertConflict(secondResolve);
            AssertConflict(await controller.ResolveCancelledPaymentCase(fixture.CancelledCaseId,
                new("must not overwrite cancelled note"), CancellationToken.None));
            var stored = await db.PaymentReconciliationCases.AsNoTracking().SingleAsync(item => item.Id == fixture.PaymentCaseId);
            Assert.Equal("matched duplicate payment", stored.ResolutionNote);
            Assert.Equal(fixture.UserId, stored.ResolvedByUserId);
            Assert.NotNull(stored.ResolvedAt);
            var storedCancelled = await db.CancelledOrderPaymentReconciliations.AsNoTracking()
                .SingleAsync(item => item.Id == fixture.CancelledCaseId);
            Assert.Equal("reviewed late payment", storedCancelled.ResolutionNote);
            Assert.Equal(fixture.UserId, storedCancelled.ResolvedByUserId);
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [CouponSqlServerFact]
    public async Task ConcurrentResolveRequestsForBothTypesAllowExactlyOneWinner()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard);
        try
        {
            var results = await Task.WhenAll(
                ResolvePaymentAsync(guard, fixture.PaymentCaseId, fixture.UserId, "admin one"),
                ResolvePaymentAsync(guard, fixture.PaymentCaseId, fixture.SecondUserId, "admin two"))
                .WaitAsync(TimeSpan.FromSeconds(20));
            Assert.Single(results, result => result is NoContentResult);
            Assert.Single(results, IsConflict);

            var cancelledResults = await Task.WhenAll(
                ResolveCancelledAsync(guard, fixture.CancelledCaseId, fixture.UserId, "admin one"),
                ResolveCancelledAsync(guard, fixture.CancelledCaseId, fixture.SecondUserId, "admin two"))
                .WaitAsync(TimeSpan.FromSeconds(20));
            Assert.Single(cancelledResults, result => result is NoContentResult);
            Assert.Single(cancelledResults, IsConflict);

            await using var verify = CreateContext(guard);
            var paymentCase = await verify.PaymentReconciliationCases.AsNoTracking().SingleAsync(item => item.Id == fixture.PaymentCaseId);
            var cancelledCase = await verify.CancelledOrderPaymentReconciliations.AsNoTracking().SingleAsync(item => item.Id == fixture.CancelledCaseId);
            Assert.Equal(PaymentReconciliationStatus.Resolved, paymentCase.Status);
            Assert.Equal(PaymentReconciliationStatus.Resolved, cancelledCase.Status);
            Assert.Contains(paymentCase.ResolutionNote, new[] { "admin one", "admin two" });
            Assert.Contains(cancelledCase.ResolutionNote, new[] { "admin one", "admin two" });
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [CouponSqlServerFact]
    public async Task ResolveReturnsNotFoundForMissingIdsInBothTables()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(guard);
        try
        {
            await using var db = CreateContext(guard);
            var controller = NewController(db, fixture.UserId);
            var paymentResult = await controller.ResolvePaymentCase(int.MaxValue, new("reviewed"), CancellationToken.None);
            var cancelledResult = await controller.ResolveCancelledPaymentCase(int.MaxValue, new("reviewed"), CancellationToken.None);
            AssertNotFound(paymentResult);
            AssertNotFound(cancelledResult);
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    private static async Task<IActionResult> ResolvePaymentAsync(CouponTestDatabaseGuard guard, int id, string userId, string note)
    {
        await using var db = CreateContext(guard);
        return await NewController(db, userId).ResolvePaymentCase(id, new(note), CancellationToken.None);
    }

    private static async Task<IActionResult> ResolveCancelledAsync(CouponTestDatabaseGuard guard, int id, string userId, string note)
    {
        await using var db = CreateContext(guard);
        return await NewController(db, userId).ResolveCancelledPaymentCase(id, new(note), CancellationToken.None);
    }

    private static AdminPaymentReconciliationsController NewController(AppDbContext db, string userId)
    {
        var controller = new AdminPaymentReconciliationsController(db);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AppClaimTypes.UserId, userId)], "test"))
            }
        };
        return controller;
    }

    private static async Task<Fixture> SeedAsync(CouponTestDatabaseGuard guard)
    {
        await using var db = CreateContext(guard);
        await db.Database.MigrateAsync();
        var suffix = Guid.NewGuid().ToString("N");
        var user = new AppUser
        {
            Id = suffix,
            UserName = $"recon-{suffix}",
            NormalizedUserName = $"RECON-{suffix}",
            FullName = "Reconciliation integration test"
        };
        var secondUserId = Guid.NewGuid().ToString("N");
        var secondUser = new AppUser
        {
            Id = secondUserId,
            UserName = $"recon-admin-{secondUserId}",
            NormalizedUserName = $"RECON-ADMIN-{secondUserId}",
            FullName = "Second reconciliation admin"
        };
        var order = new Order
        {
            OrderNumber = $"REC-{suffix[..16]}",
            UserId = user.Id,
            RecipientName = "Reconciliation test",
            Phone = "0900000000",
            AddressLine = "Test address",
            PaymentMethod = PaymentMethod.VnPay,
            OrderStatus = OrderStatus.Cancelled,
            PaymentStatus = PaymentStatus.Paid,
            Subtotal = 1000,
            ShippingFee = 0,
            TotalAmount = 1000
        };
        var primary = NewPayment(order, $"p-{suffix}-1", isPrimary: true);
        var duplicate = NewPayment(order, $"p-{suffix}-2", isPrimary: false);
        var cancelledPayment = NewPayment(order, $"p-{suffix}-3", isPrimary: false);
        var paymentCase = new PaymentReconciliationCase
        {
            DuplicatePayment = duplicate,
            PrimaryPayment = primary
        };
        var cancelledCase = new CancelledOrderPaymentReconciliation
        {
            Order = order,
            Payment = cancelledPayment
        };
        try
        {
            db.Users.Add(user);
            db.Users.Add(secondUser);
            db.Orders.Add(order);
            db.PaymentReconciliationCases.Add(paymentCase);
            db.CancelledOrderPaymentReconciliations.Add(cancelledCase);
            await db.SaveChangesAsync();
        }
        catch
        {
            await CleanupPartialAsync(guard, user.Id, secondUser.Id, order.OrderNumber);
            throw;
        }
        return new Fixture(user.Id, secondUserId, order.Id, order.OrderNumber, paymentCase.Id, cancelledCase.Id,
            primary.Id, duplicate.Id, cancelledPayment.Id);
    }

    private static Payment NewPayment(Order order, string txnRef, bool isPrimary) => new()
    {
        Order = order,
        Provider = "vnpay",
        Status = PaymentAttemptStatus.Succeeded,
        IsPrimary = isPrimary,
        Amount = order.TotalAmount,
        TxnRef = txnRef,
        ProviderTransactionNo = $"TX-{txnRef}",
        CreatedAt = DateTime.UtcNow,
        PaidAt = DateTime.UtcNow
    };

    private static async Task<CouponTestDatabaseGuard> VerifiedGuardAsync()
    {
        var guard = CouponTestDatabaseGuard.ReadFromEnvironment();
        await guard.VerifyDatabaseTargetAsync();
        return guard;
    }

    private static AppDbContext CreateContext(CouponTestDatabaseGuard guard) => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(guard.ConnectionString.ConnectionString, sql => sql.CommandTimeout(15))
            .Options);

    private static async Task CleanupAsync(CouponTestDatabaseGuard guard, Fixture fixture)
    {
        await using var db = CreateContext(guard);
        await db.CancelledOrderPaymentReconciliations.Where(item => item.OrderId == fixture.OrderId).ExecuteDeleteAsync();
        await db.PaymentReconciliationCases.Where(item => item.OrderId == fixture.OrderId).ExecuteDeleteAsync();
        await db.Orders.Where(item => item.Id == fixture.OrderId).ExecuteDeleteAsync();
        await db.Users.Where(item => item.Id == fixture.UserId).ExecuteDeleteAsync();
        await db.Users.Where(item => item.Id == fixture.SecondUserId).ExecuteDeleteAsync();
    }

    private static async Task CleanupPartialAsync(CouponTestDatabaseGuard guard, string userId, string secondUserId, string orderNumber)
    {
        await using var db = CreateContext(guard);
        var orderIds = db.Orders.Where(item => item.OrderNumber == orderNumber).Select(item => item.Id);
        await db.CancelledOrderPaymentReconciliations.Where(item => orderIds.Contains(item.OrderId)).ExecuteDeleteAsync();
        await db.PaymentReconciliationCases.Where(item => orderIds.Contains(item.OrderId)).ExecuteDeleteAsync();
        await db.Orders.Where(item => item.OrderNumber == orderNumber).ExecuteDeleteAsync();
        await db.Users.Where(item => item.Id == userId || item.Id == secondUserId).ExecuteDeleteAsync();
    }

    private static bool IsConflict(IActionResult result) => result is ObjectResult { StatusCode: StatusCodes.Status409Conflict };

    private static void AssertConflict(IActionResult result)
    {
        Assert.True(IsConflict(result));
        Assert.Equal("RECONCILIATION_ALREADY_RESOLVED", Assert.IsAssignableFrom<ProblemDetails>(Assert.IsType<ObjectResult>(result).Value).Extensions["code"]);
    }

    private static void AssertNotFound(IActionResult result)
    {
        var response = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status404NotFound, response.StatusCode);
    }

    private sealed record Fixture(string UserId, string SecondUserId, int OrderId, string OrderNumber, int PaymentCaseId,
        int CancelledCaseId, int PrimaryPaymentId, int DuplicatePaymentId, int CancelledPaymentId);
}
