using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class AdminCouponsAuthorizationTests
{
    private const string Issuer = "CouponAuthorizationTests";
    private const string Audience = "CouponAuthorizationTestsClient";
    private const string SigningKey = "CouponAuthorizationTestsSigningKeyMustBeAtLeast32Characters";
    private const string CouponEndpoint = "/api/admin/coupons";

    [Fact]
    public async Task CouponEndpointAllowsAdminAndMarketingAndForbidsCustomerOverHttp()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(AdminCouponsController).Assembly.GetName().Name,
            EnvironmentName = "Testing"
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = SigningKey,
            ["Jwt:Issuer"] = Issuer,
            ["Jwt:Audience"] = Audience
        });
        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(AdminCouponsController).Assembly);

        await using var app = builder.Build();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.Run(context =>
        {
            // This middleware runs after authorization and before MVC invokes the action,
            // so a successful request proves access without requiring a database.
            context.Response.StatusCode = context.GetEndpoint() is null
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status204NoContent;
            return Task.CompletedTask;
        });
        app.MapControllers();

        await app.StartAsync();
        try
        {
            var addresses = app.Services.GetRequiredService<IServer>()
                .Features.Get<IServerAddressesFeature>()!;
            using var client = new HttpClient { BaseAddress = new Uri(addresses.Addresses.Single()) };

            using var adminResponse = await SendAsRole(client, AppRoles.Admin);
            using var marketingResponse = await SendAsRole(client, AppRoles.Marketing);
            using var customerResponse = await SendAsRole(client, AppRoles.Customer);
            using var anonymousResponse = await client.GetAsync(CouponEndpoint);

            Assert.Equal(HttpStatusCode.NoContent, adminResponse.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, marketingResponse.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, customerResponse.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        }
        finally
        {
            await app.StopAsync();
        }
    }

    private static async Task<HttpResponseMessage> SendAsRole(HttpClient client, string role)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, CouponEndpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(role));
        return await client.SendAsync(request);
    }

    private static string CreateToken(string role)
    {
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims:
            [
                new Claim(AppClaimTypes.UserId, $"coupon-auth-{role.ToLowerInvariant()}"),
                new Claim(AppClaimTypes.Role, role)
            ],
            notBefore: now.AddSeconds(-5),
            expires: now.AddMinutes(1),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
                SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
