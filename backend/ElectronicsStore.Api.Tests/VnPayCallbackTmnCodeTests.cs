using System.Net;
using System.Security.Cryptography;
using System.Text;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Services.Payments;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class VnPayCallbackTmnCodeTests
{
    private const string Secret = "0123456789abcdef0123456789abcdef";

    [Theory]
    [InlineData(false, null)]
    [InlineData(false, "87654321")]
    [InlineData(true, null)]
    [InlineData(true, "87654321")]
    public async Task InvalidTmnCodeIsRejectedBeforeEitherCallbackTouchesDatabase(bool isReturn, string? tmnCode)
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().Options);
        var environment = new TestHostEnvironment();
        var options = new VnPayOptions
        {
            ReturnUrl = "https://shop.example.test/payment/return",
            Sandbox = new VnPayEnvironmentOptions
            {
                GatewayUrl = "https://sandbox.vnpayment.vn/payment",
                TmnCode = "12345678",
                HashSecret = Secret
            }
        };
        var controller = new VnPayCallbackController(
            db,
            new VnPayService(Options.Create(options), environment, new VnPayOptionsValidator(environment)),
            NullLogger<VnPayCallbackController>.Instance);
        var query = BuildSignedQuery(tmnCode);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { Request = { Query = new QueryCollection(query) } }
        };

        var result = isReturn
            ? await controller.Return(CancellationToken.None)
            : await controller.Ipn(CancellationToken.None);

        if (isReturn)
        {
            var problem = Assert.IsType<ObjectResult>(result);
            Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
            Assert.Equal("INVALID_SIGNATURE", Assert.IsAssignableFrom<ProblemDetails>(problem.Value).Extensions["code"]);
        }
        else
        {
            var acknowledgement = Assert.IsType<JsonResult>(result).Value!;
            Assert.Equal("97", acknowledgement.GetType().GetProperty("RspCode")?.GetValue(acknowledgement));
        }
    }

    private static Dictionary<string, StringValues> BuildSignedQuery(string? tmnCode)
    {
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Amount"] = "100000",
            ["vnp_ResponseCode"] = "00",
            ["vnp_TxnRef"] = "test-txn-ref",
            ["vnp_TransactionNo"] = "1234567890",
            ["vnp_TransactionStatus"] = "00"
        };
        if (tmnCode is not null) values["vnp_TmnCode"] = tmnCode;
        var canonical = string.Join("&", values.Select(pair =>
            $"{WebUtility.UrlEncode(pair.Key)}={WebUtility.UrlEncode(pair.Value)}"));
        var signature = Convert.ToHexString(HMACSHA512.HashData(
            Encoding.UTF8.GetBytes(Secret), Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
        var query = values.ToDictionary(pair => pair.Key, pair => new StringValues(pair.Value), StringComparer.Ordinal);
        query["vnp_SecureHash"] = new StringValues(signature);
        return query;
    }

    private sealed class TestHostEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "ElectronicsStore.Api.Tests";
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
