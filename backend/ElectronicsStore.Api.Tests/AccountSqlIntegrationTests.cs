using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Extensions;
using ElectronicsStore.Api.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ElectronicsStore.Api.Tests;

/// <summary>Đăng ký, đổi role và thu hồi token, chạy qua HTTP trên SQL Server thật.</summary>
[Collection(OrderLifecycleSqlCollection.Name)]
public sealed class AccountSqlIntegrationTests
{
    private const string Password = "matkhau123";

    [OrderLifecycleSqlFact]
    public async Task ConcurrentRegistrationsWithSameEmailCreateOneAccountWithCustomerRole()
    {
        await using var api = await TestApi.StartAsync();
        var email = api.NewEmail();

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => api.RegisterAsync(email)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Equal(5, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal([AppRoles.Customer], await api.RolesOfAsync(email));
    }

    [OrderLifecycleSqlFact]
    public async Task RoleChangeRevokesOldTokenAndNewLoginGetsNewRole()
    {
        await using var api = await TestApi.StartAsync();
        var (adminToken, _) = await api.CreateAndLoginAsync(AppRoles.Admin);
        var (oldToken, email) = await api.CreateAndLoginAsync(AppRoles.Customer);
        Assert.Equal(HttpStatusCode.OK, await api.MeAsync(oldToken));

        var userId = await api.WithUsersAsync(async users => (await users.FindByEmailAsync(email))!.Id);
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/users/{userId}/roles")
        {
            Content = JsonContent.Create(new { roles = new[] { AppRoles.Marketing } })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        using var response = await api.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([AppRoles.Marketing], await api.RolesOfAsync(email));
        Assert.Equal(HttpStatusCode.Unauthorized, await api.MeAsync(oldToken));
        Assert.Equal(HttpStatusCode.OK, await api.MeAsync(await api.LoginAsync(email)));
        Assert.Equal(HttpStatusCode.OK, await api.MeAsync(adminToken));
    }

    [OrderLifecycleSqlFact]
    public async Task WrongPasswordLockoutKeepsActiveSessionButLongLockoutAndDeletionRevokeIt()
    {
        await using var api = await TestApi.StartAsync();
        var (token, email) = await api.CreateAndLoginAsync(AppRoles.Customer);

        for (var i = 0; i < 5; i++)
        {
            using var _ = await api.Client.PostAsJsonAsync("/api/auth/login", new { email, password = "sai-mat-khau" });
        }
        Assert.True(await api.WithUsersAsync(async users => await users.IsLockedOutAsync((await users.FindByEmailAsync(email))!)));
        Assert.Equal(HttpStatusCode.OK, await api.MeAsync(token));

        await api.WithUsersAsync(async users =>
            await users.SetLockoutEndDateAsync((await users.FindByEmailAsync(email))!, DateTimeOffset.UtcNow.AddYears(1)));
        Assert.Equal(HttpStatusCode.Unauthorized, await api.MeAsync(token));

        var (deletedToken, deletedEmail) = await api.CreateAndLoginAsync(AppRoles.Customer);
        await api.WithUsersAsync(async users => await users.DeleteAsync((await users.FindByEmailAsync(deletedEmail))!));
        Assert.Equal(HttpStatusCode.Unauthorized, await api.MeAsync(deletedToken));
    }

    [OrderLifecycleSqlTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SeederPromotesExistingAccountOnlyWhenExplicitlyAllowed(bool grant)
    {
        var email = $"account-{Guid.NewGuid():N}@example.com";
        await using var api = await TestApi.StartAsync(new Dictionary<string, string?>
        {
            ["SeedMarketing:Email"] = email,
            ["SeedMarketing:Password"] = Password,
            ["SeedMarketing:GrantToExistingUser"] = grant ? "true" : null
        });
        api.Track(email);
        using (var registered = await api.RegisterAsync(email))
        {
            Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        }

        await IdentitySeeder.SeedAsync(api.Services);

        Assert.Equal(grant, (await api.RolesOfAsync(email)).Contains(AppRoles.Marketing));
    }

    [OrderLifecycleSqlFact]
    public async Task SeederCreatesMissingAccountWithRole()
    {
        var email = $"account-{Guid.NewGuid():N}@example.com";
        await using var api = await TestApi.StartAsync(new Dictionary<string, string?>
        {
            ["SeedMarketing:Email"] = email,
            ["SeedMarketing:Password"] = Password
        });
        api.Track(email);

        await IdentitySeeder.SeedAsync(api.Services);

        Assert.Equal([AppRoles.Marketing], await api.RolesOfAsync(email));
    }

    /// <summary>API thu nhỏ chỉ gồm phần tài khoản. Tự xóa các tài khoản đã tạo khi kết thúc.</summary>
    private sealed class TestApi(WebApplication app, HttpClient client) : IAsyncDisposable
    {
        private readonly List<string> emails = [];

        public HttpClient Client => client;
        public IServiceProvider Services => app.Services;

        public static async Task<TestApi> StartAsync(Dictionary<string, string?>? settings = null)
        {
            var guard = CouponTestDatabaseGuard.ReadFromEnvironment();
            await guard.VerifyDatabaseTargetAsync();

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "khoa-chi-dung-de-chay-test-0123456789",
                ["Jwt:Issuer"] = "test",
                ["Jwt:Audience"] = "test"
            });
            builder.Configuration.AddInMemoryCollection(settings ?? []);
            builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(guard.ConnectionString.ConnectionString));
            builder.Services
                .AddIdentityCore<AppUser>(options =>
                {
                    options.User.RequireUniqueEmail = true;
                    options.Password.RequireNonAlphanumeric = false;
                    options.Password.RequireUppercase = false;
                    options.Lockout.MaxFailedAccessAttempts = 5;
                    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                    options.ClaimsIdentity.UserIdClaimType = AppClaimTypes.UserId;
                    options.ClaimsIdentity.RoleClaimType = AppClaimTypes.Role;
                })
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<AppDbContext>()
                .AddSignInManager();
            builder.Services.AddJwtAuthentication(builder.Configuration);
            builder.Services.AddTokenRevocationCheck();
            builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
            // Chính sách giới hạn số lần gọi nằm ngoài phạm vi test này nên không bật middleware
            builder.Services.AddControllers().AddApplicationPart(typeof(AuthController).Assembly);

            var app = builder.Build();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();
            await app.StartAsync();
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            return new TestApi(app, new HttpClient { BaseAddress = new Uri(address) });
        }

        public string NewEmail()
        {
            var email = $"account-{Guid.NewGuid():N}@example.com";
            emails.Add(email);
            return email;
        }

        public void Track(string email) => emails.Add(email);

        public Task<HttpResponseMessage> RegisterAsync(string email) =>
            client.PostAsJsonAsync("/api/auth/register", new { fullName = "Khách thử", email, password = Password });

        public async Task<string> LoginAsync(string email)
        {
            using var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
        }

        public async Task<(string Token, string Email)> CreateAndLoginAsync(string role)
        {
            var email = NewEmail();
            await WithUsersAsync(async users =>
            {
                var user = new AppUser { UserName = email, Email = email, FullName = "Tài khoản thử" };
                Assert.True((await users.CreateAsync(user, Password)).Succeeded);
                return await users.AddToRoleAsync(user, role);
            });
            return (await LoginAsync(email), email);
        }

        public async Task<HttpStatusCode> MeAsync(string token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        }

        public Task<IList<string>> RolesOfAsync(string email) =>
            WithUsersAsync(async users => await users.GetRolesAsync((await users.FindByEmailAsync(email))!));

        public async Task<T> WithUsersAsync<T>(Func<UserManager<AppUser>, Task<T>> action)
        {
            await using var scope = app.Services.CreateAsyncScope();
            return await action(scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>());
        }

        public async ValueTask DisposeAsync()
        {
            await using (var scope = app.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await db.Users.Where(user => emails.Contains(user.Email!)).ExecuteDeleteAsync();
            }
            client.Dispose();
            await app.DisposeAsync();
        }
    }
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class OrderLifecycleSqlTheoryAttribute : TheoryAttribute
{
    public OrderLifecycleSqlTheoryAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("COUPON_TEST_CONNECTION_STRING")))
            Skip = "Requires the isolated ElectronicsStore_CouponTests SQL Server database.";
    }
}
