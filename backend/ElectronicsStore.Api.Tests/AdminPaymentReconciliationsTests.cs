using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class AdminPaymentReconciliationsTests
{
    private const string Issuer = "AdminPaymentReconciliationTests";
    private const string Audience = "AdminPaymentReconciliationClient";
    private const string SigningKey = "AdminPaymentReconciliationSigningKeyAtLeast32Characters";

    [Fact]
    public async Task ReconciliationEndpointsRequireAdminRole()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(AdminPaymentReconciliationsController).Assembly.GetName().Name,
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
        builder.Services.AddControllers().AddApplicationPart(typeof(AdminPaymentReconciliationsController).Assembly);

        await using var app = builder.Build();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.Run(context =>
        {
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
            using var admin = await SendAsRole(client, AppRoles.Admin);
            using var customer = await SendAsRole(client, AppRoles.Customer);
            using var anonymous = await client.GetAsync("/api/admin/payment-reconciliations");
            using var cancelledAdmin = await SendAsRole(client, AppRoles.Admin, "/api/admin/cancelled-payment-reconciliations");
            using var cancelledCustomer = await SendAsRole(client, AppRoles.Customer, "/api/admin/cancelled-payment-reconciliations");
            using var cancelledAnonymous = await client.GetAsync("/api/admin/cancelled-payment-reconciliations");

            Assert.Equal(HttpStatusCode.NoContent, admin.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, customer.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, cancelledAdmin.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, cancelledCustomer.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, cancelledAnonymous.StatusCode);
        }
        finally
        {
            await app.StopAsync();
        }
    }

    [Fact]
    public async Task ListsAndResolveRejectInvalidPaginationStatusAndNotesForBothTypes()
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost;Database=unused;Integrated Security=True;Encrypt=True;TrustServerCertificate=False")
            .Options);
        var controller = NewController(db);

        AssertValidation((await controller.ListPaymentCases(0, 20, null, CancellationToken.None)).Result);
        AssertValidation((await controller.ListPaymentCases(1, 101, null, CancellationToken.None)).Result);
        AssertValidation((await controller.ListCancelledPaymentCases(int.MaxValue, 100, null, CancellationToken.None)).Result);
        AssertValidation((await controller.ListCancelledPaymentCases(1, 20, "closed", CancellationToken.None)).Result);
        AssertValidation(await controller.ResolvePaymentCase(1, null, CancellationToken.None));
        AssertValidation(await controller.ResolveCancelledPaymentCase(1, null, CancellationToken.None));
        AssertValidation(await controller.ResolvePaymentCase(1, new("  "), CancellationToken.None));
        AssertValidation(await controller.ResolveCancelledPaymentCase(1, new("  "), CancellationToken.None));
        AssertValidation(await controller.ResolvePaymentCase(1, new(new string('x', 2001)), CancellationToken.None));
        AssertValidation(await controller.ResolveCancelledPaymentCase(1, new(new string('x', 2001)), CancellationToken.None));
    }

    private static AdminPaymentReconciliationsController NewController(AppDbContext db)
    {
        var controller = new AdminPaymentReconciliationsController(db);
        controller.ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(AppClaimTypes.UserId, "admin-test-user")], "test"))
            }
        };
        return controller;
    }

    private static void AssertValidation(IActionResult? result)
    {
        var response = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, response.StatusCode);
        Assert.Equal("VALIDATION_ERROR", Assert.IsAssignableFrom<ProblemDetails>(response.Value).Extensions["code"]);
    }

    private static Task<HttpResponseMessage> SendAsRole(
        HttpClient client,
        string role,
        string path = "/api/admin/payment-reconciliations")
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(role));
        return client.SendAsync(request);
    }

    private static string CreateToken(string role)
    {
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: [new Claim(AppClaimTypes.UserId, $"reconciliation-{role.ToLowerInvariant()}"), new Claim(AppClaimTypes.Role, role)],
            notBefore: now.AddSeconds(-5),
            expires: now.AddMinutes(1),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
