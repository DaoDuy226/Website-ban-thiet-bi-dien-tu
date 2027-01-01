using System.Security.Claims;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Orders;
using ElectronicsStore.Api.Services.Checkout;
using ElectronicsStore.Api.Services.Orders;
using ElectronicsStore.Api.Services.Payments;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class CartCheckoutValidationTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData(null, 1400L)]
    [InlineData("cart-1", null)]
    public async Task CheckoutRequiresCartVersionAndExpectedTotalAmount(
        string? cartVersion,
        long? expectedTotalAmount)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost;Database=unused;User Id=unused;Password=unused;TrustServerCertificate=True")
            .Options;
        await using var db = new AppDbContext(options);
        var controller = new OrdersController(
            db,
            NullLogger<OrdersController>.Instance,
            vnPay: null!,
            pricing: null!,
            orderLifecycle: null!,
            Options.Create(new VnPayOptions()),
            vnPayOptionsValidator: null!);
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(AppClaimTypes.UserId, "checkout-validation-test")], "test"))
        };
        controller.ControllerContext = new ControllerContext { HttpContext = http };

        var result = await controller.Create(new CreateOrderRequest
        {
            CartVersion = cartVersion,
            ExpectedTotalAmount = expectedTotalAmount,
            ShippingAddress = new ShippingAddressRequest
            {
                RecipientName = "Test recipient",
                Phone = "0900000000",
                AddressLine = "Test address"
            },
            Items = [new CheckoutItemRequest { VariantId = 1, Quantity = 1 }]
        }, "checkout-validation-key", CancellationToken.None);

        var problem = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Equal("VALIDATION_ERROR", Assert.IsAssignableFrom<ProblemDetails>(problem.Value).Extensions["code"]);
    }
}
