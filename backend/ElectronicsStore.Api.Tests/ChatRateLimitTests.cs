using System.Net;
using ElectronicsStore.Api.Services.Chat;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ElectronicsStore.Api.Tests;

/// <summary>Giới hạn chat theo từng IP và theo cả website. Header "ip" giả lập nhiều máy khác nhau.</summary>
public sealed class ChatRateLimitTests
{
    private static async Task<(WebApplication App, HttpClient Client)> StartAsync(int perIp, int website)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Chat:RateLimit:PermitLimit"] = perIp.ToString(),
            ["Chat:RateLimit:GlobalPermitLimit"] = website.ToString(),
            ["Chat:RateLimit:WindowSeconds"] = "600"
        });
        builder.Services.AddStoreChat(builder.Configuration);
        var app = builder.Build();
        app.Use((context, next) =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers["ip"].ToString());
            return next();
        });
        app.UseRouting();
        app.UseRateLimiter();
        app.MapPost("/chat", () => "ok").RequireRateLimiting(ChatServiceCollectionExtensions.ChatRateLimitPolicy);
        app.MapPost("/khac", () => "ok");
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return (app, new HttpClient { BaseAddress = new Uri(address) });
    }

    private static async Task<HttpStatusCode> PostAsync(HttpClient client, string path, string ip)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("ip", ip);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    [Fact]
    public async Task WebsiteLimitStopsManyMachinesButNotOtherEndpoints()
    {
        var (app, client) = await StartAsync(perIp: 10, website: 3);
        await using var _ = app;

        for (var i = 1; i <= 3; i++)
            Assert.Equal(HttpStatusCode.OK, await PostAsync(client, "/chat", $"203.0.113.{i}"));

        Assert.Equal(HttpStatusCode.TooManyRequests, await PostAsync(client, "/chat", "203.0.113.4"));
        Assert.Equal(HttpStatusCode.OK, await PostAsync(client, "/khac", "203.0.113.4"));
    }

    [Fact]
    public async Task OneSpammingMachineDoesNotUseUpTheWebsiteLimit()
    {
        var (app, client) = await StartAsync(perIp: 2, website: 4);
        await using var _ = app;

        for (var i = 1; i <= 20; i++)
            Assert.Equal(i <= 2 ? HttpStatusCode.OK : HttpStatusCode.TooManyRequests, await PostAsync(client, "/chat", "203.0.113.1"));

        Assert.Equal(HttpStatusCode.OK, await PostAsync(client, "/chat", "203.0.113.2"));
    }
}
