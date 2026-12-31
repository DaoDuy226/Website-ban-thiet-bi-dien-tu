using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Loyalty;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Extensions;
using ElectronicsStore.Api.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class LoyaltySqlIntegrationTests
{
    private const string Issuer = "LoyaltyIntegrationTests";
    private const string Audience = "LoyaltyIntegrationClient";
    private const string SigningKey = "LocalLoyaltyIntegrationTestsSigningKeyOnly";
    private const string AdminPath = "/api/admin/wheel-prizes";
    private const string WheelPath = "/api/loyalty/wheel";
    private const string SpinPath = WheelPath + "/spin";
    private const string ProfilePath = "/api/loyalty/me";

    [LoyaltyLocalDbFact]
    public async Task ApiEnforcesRolesAndGrantsOnlyOneCouponPerVietnamDay()
    {
        // Always use a new local database, independent of application connection settings.
        var connection = $@"Server=(localdb)\MSSQLLocalDB;Database=ElectronicsStore_LoyaltyTests_{Guid.NewGuid():N};Integrated Security=true;TrustServerCertificate=true";
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).Options;
        await using var setup = new AppDbContext(options);
        var now = new DateTimeOffset(2026, 12, 31, 16, 59, 0, TimeSpan.Zero);
        var clock = new FixedTimeProvider(now);

        try
        {
            await setup.Database.MigrateAsync();
            Assert.False(setup.Database.HasPendingModelChanges());

            var customer = new AppUser { Id = "loyalty-customer", UserName = "loyalty-customer" };
            var other = new AppUser { Id = "other-customer", UserName = "other-customer" };
            var coupon = new Coupon
            {
                Code = "LOYALTY-QA-117", DiscountType = DiscountType.FixedAmount, DiscountValue = 100_000,
                StartsAt = now.UtcDateTime.AddHours(-1), EndsAt = now.UtcDateTime.AddHours(1)
            };
            setup.AddRange(customer, other, coupon);
            setup.Orders.AddRange(
                new Order { OrderNumber = "LOYALTY-1", UserId = customer.Id, OrderStatus = OrderStatus.Delivered, TotalAmount = 15_000_000 },
                new Order { OrderNumber = "LOYALTY-2", UserId = customer.Id, OrderStatus = OrderStatus.Cancelled, TotalAmount = 30_000_000 });
            await setup.SaveChangesAsync();

            await using var app = CreateApp(connection, clock);
            await app.StartAsync();
            using var client = new HttpClient
            {
                BaseAddress = new Uri(app.Services.GetRequiredService<IServer>()
                    .Features.Get<IServerAddressesFeature>()!.Addresses.Single())
            };

            await AssertStatus(client, HttpMethod.Post, SpinPath, null, HttpStatusCode.Unauthorized);
            await AssertStatus(client, HttpMethod.Get, WheelPath, null, HttpStatusCode.Unauthorized);
            await AssertStatus(client, HttpMethod.Post, SpinPath, AppRoles.Admin, HttpStatusCode.Forbidden);
            await AssertStatus(client, HttpMethod.Post, SpinPath, AppRoles.Marketing, HttpStatusCode.Forbidden);
            await AssertStatus(client, HttpMethod.Get, AdminPath, AppRoles.Customer, HttpStatusCode.Forbidden);
            await AssertStatus(client, HttpMethod.Put, AdminPath, AppRoles.Customer, HttpStatusCode.Forbidden);
            await AssertStatus(client, HttpMethod.Get, AdminPath, AppRoles.Admin, HttpStatusCode.OK);

            using var list = await SendAsync(client, HttpMethod.Get, AdminPath, AppRoles.Marketing);
            var prizes = (await list.Content.ReadFromJsonAsync<AdminWheelPrizeDto[]>())!;
            Assert.Equal(6, prizes.Length);

            var changes = prizes.Select((prize, index) => new UpdateWheelPrizeRequest(prize.Id, "Voucher thử",
                7, coupon.Id, prize.ColorHex, prize.SortOrder, index == 0)).ToList();
            using var invalid = await SendAsync(client, HttpMethod.Put, AdminPath, AppRoles.Marketing,
                body: new UpdateWheelRequest([changes[0] with { Weight = 0 }]));
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            using var update = await SendAsync(client, HttpMethod.Put, AdminPath, AppRoles.Marketing,
                body: new UpdateWheelRequest(changes));
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);

            using var wheelResponse = await SendAsync(client, HttpMethod.Get, WheelPath, AppRoles.Customer);
            var wheelJson = await wheelResponse.Content.ReadAsStringAsync();
            Assert.DoesNotContain("\"weight\"", wheelJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(coupon.Code, wheelJson);
            var wheel = (await wheelResponse.Content.ReadFromJsonAsync<WheelDto>())!;
            Assert.True(wheel.CanSpinToday);
            Assert.Single(wheel.Prizes);
            Assert.Equal("Voucher thử", wheel.Prizes[0].Label);

            var results = await Task.WhenAll(
                SendAsync(client, HttpMethod.Post, SpinPath, AppRoles.Customer),
                SendAsync(client, HttpMethod.Post, SpinPath, AppRoles.Customer));
            using var success = Assert.Single(results, response => response.StatusCode == HttpStatusCode.OK);
            using var conflict = Assert.Single(results, response => response.StatusCode == HttpStatusCode.Conflict);
            using var problem = JsonDocument.Parse(await conflict.Content.ReadAsStringAsync());
            Assert.Equal("ALREADY_SPUN_TODAY", problem.RootElement.GetProperty("code").GetString());
            var result = (await success.Content.ReadFromJsonAsync<WheelSpinDto>())!;
            Assert.Equal(coupon.Code, result.CouponCode);
            Assert.Equal(wheel.Prizes[0], result.Prizes[result.PrizeIndex]);
            Assert.Equal(now.UtcDateTime.AddMinutes(1), result.NextSpinAtUtc);
            Assert.Single(await setup.UserSpinLogs.ToListAsync());
            Assert.Single(await setup.UserClaimedCoupons.ToListAsync());

            using var profileResponse = await SendAsync(client, HttpMethod.Get, ProfilePath, AppRoles.Customer);
            var profile = (await profileResponse.Content.ReadFromJsonAsync<LoyaltyProfileDto>())!;
            Assert.Equal("Gold", profile.Tier);
            Assert.Equal(15_000_000L, profile.TotalSpent);
            Assert.True(profile.FreeShippingUnlocked);
            Assert.False(profile.CanSpinToday);
            Assert.Equal(coupon.Code, Assert.Single(profile.ClaimedCoupons).CouponCode);

            using var otherResponse = await SendAsync(client, HttpMethod.Get, ProfilePath, AppRoles.Customer, other.Id);
            var otherProfile = (await otherResponse.Content.ReadFromJsonAsync<LoyaltyProfileDto>())!;
            Assert.Empty(otherProfile.ClaimedCoupons);
            Assert.True(otherProfile.CanSpinToday);

            clock.Now = now.AddHours(2);
            using var nextDay = await SendAsync(client, HttpMethod.Post, SpinPath, AppRoles.Customer);
            var nextResult = (await nextDay.Content.ReadFromJsonAsync<WheelSpinDto>())!;
            Assert.Equal(HttpStatusCode.OK, nextDay.StatusCode);
            Assert.Null(nextResult.CouponCode);
            Assert.Equal(2, await setup.UserSpinLogs.CountAsync());
            Assert.Equal(1, await setup.UserClaimedCoupons.CountAsync());
        }
        finally
        {
            await setup.Database.EnsureDeletedAsync();
        }
    }

    private static WebApplication CreateApp(string connection, TimeProvider clock)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(LoyaltyController).Assembly.GetName().Name,
            EnvironmentName = "Testing"
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = SigningKey, ["Jwt:Issuer"] = Issuer, ["Jwt:Audience"] = Audience
        });
        builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connection));
        builder.Services.AddSingleton(clock);
        builder.Services.AddScoped<LoyaltyService>();
        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddControllers().AddApplicationPart(typeof(LoyaltyController).Assembly);
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        return app;
    }

    private static async Task AssertStatus(HttpClient client, HttpMethod method, string path, string? role, HttpStatusCode status)
    {
        using var response = await SendAsync(client, method, path, role);
        Assert.Equal(status, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path,
        string? role, string userId = "loyalty-customer", UpdateWheelRequest? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (role is not null)
        {
            var token = new JwtSecurityToken(Issuer, Audience,
                [new Claim(AppClaimTypes.UserId, userId), new Claim(AppClaimTypes.Role, role)],
                expires: DateTime.UtcNow.AddMinutes(5),
                signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
                    SecurityAlgorithms.HmacSha256));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        }

        return await client.SendAsync(request);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class LoyaltyLocalDbFactAttribute : FactAttribute
{
    public LoyaltyLocalDbFactAttribute()
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("LOYALTY_TEST_LOCALDB") != "1")
        {
            Skip = "Set LOYALTY_TEST_LOCALDB=1 on Windows with SQL Server LocalDB.";
        }
    }
}
