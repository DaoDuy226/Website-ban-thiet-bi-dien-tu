using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ElectronicsStore.Api.Extensions;
using ElectronicsStore.Api.Services.Chat;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class ProxyAndAuthRateLimitTests
{
    private static async Task<(WebApplication App, HttpClient Client)> StartAsync(
        Dictionary<string, string?>? settings = null, IPAddress? connectionIp = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(settings ?? []);
        builder.Services.AddTrustedForwardedHeaders(builder.Configuration);
        builder.Services.AddStoreChat(builder.Configuration);
        builder.Services.AddAuthRateLimit(builder.Configuration);

        var app = builder.Build();
        if (connectionIp is not null)
        {
            // Giả lập request đến từ một máy khác
            app.Use((context, next) =>
            {
                context.Connection.RemoteIpAddress = connectionIp;
                return next();
            });
        }
        app.UseForwardedHeaders();
        app.UseRouting();
        app.UseRateLimiter();
        app.MapGet("/ip", (HttpContext context) => $"{context.Connection.RemoteIpAddress} {context.Request.Scheme}");
        app.MapPost("/login", () => "ok").RequireRateLimiting(AuthRateLimiting.LoginPolicy);
        app.MapPost("/register", () => "ok").RequireRateLimiting(AuthRateLimiting.RegisterPolicy);

        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return (app, new HttpClient { BaseAddress = new Uri(address) });
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string? forwardedFor)
    {
        using var request = new HttpRequestMessage(method, path);
        if (forwardedFor is not null)
        {
            request.Headers.Add("X-Forwarded-For", forwardedFor);
            request.Headers.Add("X-Forwarded-Proto", "https");
        }
        return await client.SendAsync(request);
    }

    [Fact]
    public async Task HeaderFromLocalProxyIsTrusted()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;
        using var response = await SendAsync(client, HttpMethod.Get, "/ip", "203.0.113.7");
        Assert.Equal("203.0.113.7 https", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task HeaderFromUnknownMachineIsIgnored()
    {
        var (app, client) = await StartAsync(connectionIp: IPAddress.Parse("198.51.100.9"));
        await using var _ = app;
        using var response = await SendAsync(client, HttpMethod.Get, "/ip", "203.0.113.7");
        Assert.Equal("198.51.100.9 http", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("ForwardedHeaders:KnownProxies:0", "198.51.100.9")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "198.51.100.0/24")]
    public async Task HeaderFromConfiguredProxyIsTrusted(string key, string value)
    {
        var (app, client) = await StartAsync(new() { [key] = value }, IPAddress.Parse("198.51.100.9"));
        await using var _ = app;
        using var response = await SendAsync(client, HttpMethod.Get, "/ip", "203.0.113.7");
        Assert.Equal("203.0.113.7 https", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public void InvalidProxyConfigurationFailsWithClearMessage()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ForwardedHeaders:KnownProxies:0"] = "abc" })
            .Build();
        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddTrustedForwardedHeaders(config));
        Assert.Contains("abc", error.Message);
    }

    [Fact]
    public async Task LoginLimitIsPerIpAndSeparateFromRegister()
    {
        var (app, client) = await StartAsync(new()
        {
            ["Auth:RateLimit:LoginPermitLimit"] = "2",
            ["Auth:RateLimit:RegisterPermitLimit"] = "1"
        });
        await using var _ = app;

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/login", "203.0.113.1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/login", "203.0.113.1")).StatusCode);

        using var rejected = await SendAsync(client, HttpMethod.Post, "/login", "203.0.113.1");
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal("application/problem+json", rejected.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(rejected.Headers.RetryAfter);
        var body = await rejected.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("AUTH_RATE_LIMITED", body.GetProperty("code").GetString());

        // Người khác và API đăng ký không bị ảnh hưởng
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/login", "203.0.113.2")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/register", "203.0.113.1")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests,
            (await SendAsync(client, HttpMethod.Post, "/register", "203.0.113.1")).StatusCode);
    }
}
