using System.Security.Claims;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Orders;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Checkout;
using ElectronicsStore.Api.Services.Orders;
using ElectronicsStore.Api.Services.Payments;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed partial class OrderLifecycleSqlIntegrationTests
{
    [OrderLifecycleSqlFact]
    public async Task VnPayReplayWithUsablePaymentUrlDoesNotCreateAnotherAttempt()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(
            guard, PaymentMethod.VnPay, quantity: 1, soldCount: 0,
            withCoupon: false, retryAge: TimeSpan.FromMinutes(1));

        const string key = "vnpay-replay-active-url";

        try
        {
            await using (var seedDb = CreateContext(guard))
            {
                await seedDb.Orders
                    .Where(order => order.Id == fixture.OrderId)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(order => order.IdempotencyKey, key));
            }

            await using var db = CreateContext(guard);
            var controller = CreateVnPayOrdersController(db, fixture.UserId);

            var result = await controller.Create(
                ReplayRequest(fixture.VariantId),
                key,
                CancellationToken.None);

            var response = Assert.IsType<OkObjectResult>(result);
            var orderResponse = Assert.IsType<OrderResponse>(response.Value);

            Assert.Equal(fixture.OrderId, orderResponse.OrderId);
            Assert.Equal("https://example.test/retry", orderResponse.PaymentUrl);

            await using var verifyDb = CreateContext(guard);
            Assert.Equal(2, await verifyDb.Payments
                .CountAsync(payment => payment.OrderId == fixture.OrderId));
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task VnPayReplayAfterExpiredAttemptCreatesRetryWithinOriginalDeadline()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(
            guard, PaymentMethod.VnPay, quantity: 1, soldCount: 0,
            withCoupon: false, firstAttemptAge: TimeSpan.FromMinutes(1));

        const string key = "vnpay-replay-expired-attempt";

        try
        {
            DateTime originalDeadline;

            await using (var seedDb = CreateContext(guard))
            {
                await seedDb.Orders
                    .Where(order => order.Id == fixture.OrderId)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(order => order.IdempotencyKey, key));

                originalDeadline = await seedDb.Payments
                    .Where(payment => payment.OrderId == fixture.OrderId)
                    .Select(payment => payment.ExpiresAt!.Value)
                    .SingleAsync();
            }

            await using (var db = CreateContext(guard))
            {
                var controller = CreateVnPayOrdersController(db, fixture.UserId);

                var result = await controller.Create(
                    ReplayRequest(fixture.VariantId),
                    key,
                    CancellationToken.None);

                var response = Assert.IsType<OkObjectResult>(result);
                var orderResponse = Assert.IsType<OrderResponse>(response.Value);

                Assert.Equal(fixture.OrderId, orderResponse.OrderId);
                Assert.False(string.IsNullOrWhiteSpace(orderResponse.PaymentUrl));
                Assert.NotNull(orderResponse.TxnRef);
                Assert.NotNull(orderResponse.PaymentExpiresAt);
                Assert.Equal(originalDeadline, orderResponse.PaymentExpiresAt.Value);
            }

            await using var verifyDb = CreateContext(guard);
            var attempts = await verifyDb.Payments
                .Where(payment => payment.OrderId == fixture.OrderId)
                .OrderBy(payment => payment.CreatedAt)
                .ToListAsync();

            Assert.Equal(2, attempts.Count);
            Assert.Equal(PaymentAttemptStatus.Expired, attempts[0].Status);
            Assert.Equal(PaymentAttemptStatus.Pending, attempts[1].Status);
            Assert.Equal(originalDeadline, attempts[1].ExpiresAt);
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    [OrderLifecycleSqlFact]
    public async Task VnPayReplayAfterOriginalDeadlineIsRejectedWithoutCreatingAttempt()
    {
        var guard = await VerifiedGuardAsync();
        var fixture = await SeedAsync(
            guard, PaymentMethod.VnPay, quantity: 1, soldCount: 0,
            withCoupon: false, firstAttemptAge: TimeSpan.FromMinutes(20));

        const string key = "vnpay-replay-deadline-expired";

        try
        {
            await using (var seedDb = CreateContext(guard))
            {
                await seedDb.Orders
                    .Where(order => order.Id == fixture.OrderId)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(order => order.IdempotencyKey, key));
            }

            await using (var db = CreateContext(guard))
            {
                var controller = CreateVnPayOrdersController(db, fixture.UserId);

                var result = await controller.Create(
                    ReplayRequest(fixture.VariantId),
                    key,
                    CancellationToken.None);

                AssertProblem(
                    result,
                    StatusCodes.Status409Conflict,
                    "PAYMENT_RETRY_UNAVAILABLE");
            }

            await using var verifyDb = CreateContext(guard);
            Assert.Equal(1, await verifyDb.Payments
                .CountAsync(payment => payment.OrderId == fixture.OrderId));
        }
        finally
        {
            await CleanupAsync(guard, fixture);
        }
    }

    private static CreateOrderRequest ReplayRequest(int variantId) => new()
    {
        CartVersion = "cart-1",
        PaymentMethod = "vnpay",
        ShippingAddress = new ShippingAddressRequest
        {
            RecipientName = "Lifecycle",
            Phone = "0900000000",
            AddressLine = "Test"
        },
        Items =
        [
            new CheckoutItemRequest
            {
                VariantId = variantId,
                Quantity = 1
            }
        ],
        ExpectedTotalAmount = 800
    };

    private static OrdersController CreateVnPayOrdersController(
        AppDbContext db,
        string userId)
    {
        var environment = new RetryTestHostEnvironment();
        var options = new VnPayOptions
        {
            ReturnUrl = "https://example.test/payment/return",
            Sandbox = new VnPayEnvironmentOptions
            {
                GatewayUrl = "https://sandbox.vnpayment.vn/payment",
                TmnCode = "12345678",
                HashSecret = "0123456789abcdef0123456789abcdef"
            }
        };

        var validator = new VnPayOptionsValidator(environment);
        var optionsWrapper = Microsoft.Extensions.Options.Options.Create(options);

        var controller = new OrdersController(
            db,
            NullLogger<OrdersController>.Instance,
            new VnPayService(optionsWrapper, environment, validator),
            new CheckoutPricingService(db),
            new OrderLifecycleService(db),
            optionsWrapper,
            validator);

        var httpContext = new DefaultHttpContext();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(AppClaimTypes.UserId, userId)],
            "SQL integration test"));

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext
        };

        return controller;
    }

    private sealed class RetryTestHostEnvironment : IHostEnvironment
    {
        public string ApplicationName { get; set; } = "ElectronicsStore.Api.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public string EnvironmentName { get; set; } = Environments.Development;
    }
}
