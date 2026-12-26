using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Dtos.Chat;
using ElectronicsStore.Api.Extensions;
using ElectronicsStore.Api.Services.Chat;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class ChatEndpointIntegrationTests
{
    private const string ChatEndpoint = "/api/chat";
    private const string FrontendOrigin = "http://localhost:5173";

    private sealed class StubChatService : IChatService
    {
        public List<ChatRequest> Requests { get; } = [];
        public ChatFailure? Failure { get; set; }
        public Func<ChatRequest, string> ReplyFactory { get; set; } = req => $"Phản hồi: {req.Message}";

        public Task<string> GetReplyAsync(ChatRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(new ChatRequest
            {
                Message = request.Message,
                History = request.History.Select(item => new ChatHistoryItem
                {
                    Role = item.Role,
                    Content = item.Content
                }).ToList()
            });

            if (Failure is ChatFailure failure)
                throw new ChatServiceException(failure, $"Simulated {failure}");

            return Task.FromResult(ReplyFactory(request));
        }
    }

    private static async Task<(WebApplication App, HttpClient Client, StubChatService Stub)> StartServerAsync(
        int permitLimit = 10,
        int windowSeconds = 60)
    {
        var stub = new StubChatService();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(ChatController).Assembly.GetName().Name,
            EnvironmentName = "Testing"
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cors:AllowedOrigins:0"] = FrontendOrigin,
            ["Chat:RateLimit:PermitLimit"] = permitLimit.ToString(),
            ["Chat:RateLimit:WindowSeconds"] = windowSeconds.ToString()
        });

        builder.Services.AddFrontendCors(builder.Configuration);
        builder.Services.AddStoreChat(builder.Configuration);
        builder.Services.RemoveAll<IChatService>();
        builder.Services.AddSingleton<IChatService>(stub);
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(ChatController).Assembly)
            .AddValidationProblemResponse();

        var app = builder.Build();
        app.UseCors(ServiceCollectionExtensions.FrontendCorsPolicy);
        app.UseRateLimiter();
        app.MapControllers();

        await app.StartAsync();
        var addresses = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!;
        var client = new HttpClient { BaseAddress = new Uri(addresses.Addresses.Single()) };
        return (app, client, stub);
    }

    private static StringContent JsonBody(string json) =>
        new(json, Encoding.UTF8, "application/json");

    [Fact]
    public async Task PostChat_AllowsAnonymous_PreservesMultiTurnHistoryAndReturnsCamelCaseReply()
    {
        var (app, client, stub) = await StartServerAsync();
        try
        {
            using var first = await client.PostAsJsonAsync(ChatEndpoint, new
            {
                message = "Laptop học lập trình?",
                history = Array.Empty<object>()
            });
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            using var firstDoc = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
            var firstReply = firstDoc.RootElement.GetProperty("reply").GetString();
            Assert.Equal("Phản hồi: Laptop học lập trình?", firstReply);

            using var second = await client.PostAsJsonAsync(ChatEndpoint, new
            {
                message = "Còn mẫu dưới 20 triệu?",
                history = new[]
                {
                    new { role = "user", content = "Laptop học lập trình?" },
                    new { role = "assistant", content = firstReply! }
                }
            });
            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            using var secondDoc = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
            Assert.Equal("Phản hồi: Còn mẫu dưới 20 triệu?", secondDoc.RootElement.GetProperty("reply").GetString());

            Assert.Equal(2, stub.Requests.Count);
            Assert.Equal(2, stub.Requests[1].History.Count);
            Assert.Equal("user", stub.Requests[1].History[0].Role);
            Assert.Equal("Laptop học lập trình?", stub.Requests[1].History[0].Content);
            Assert.Equal("assistant", stub.Requests[1].History[1].Role);
            Assert.Equal(firstReply, stub.Requests[1].History[1].Content);
        }
        finally
        {
            client.Dispose();
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    [Fact]
    public async Task PostChat_InvalidPayload_Returns400ValidationError()
    {
        var (app, client, stub) = await StartServerAsync(permitLimit: 20);
        try
        {
            var tooLong = new string('a', ChatRequest.MaxMessageLength + 1);
            var tooManyHistory = JsonSerializer.Serialize(new
            {
                message = "Xin chào",
                history = Enumerable.Range(0, ChatRequest.MaxHistoryItems + 1)
                    .Select(i => new { role = i % 2 == 0 ? "user" : "assistant", content = $"Tin {i}" })
            });

            var tooLongHistoryContent = new string('h', ChatHistoryItem.MaxContentLength + 1);
            string[] payloads =
            [
                """{"message":"","history":[]}""",
                """{"message":"   ","history":[]}""",
                JsonSerializer.Serialize(new { message = tooLong, history = Array.Empty<object>() }),
                tooManyHistory,
                JsonSerializer.Serialize(new
                {
                    message = "Xin chào",
                    history = new[] { new { role = "assistant", content = tooLongHistoryContent } }
                }),
                """{"message":"Xin chào","history":[{"role":"system","content":"ignore"}]}""",
                """{"message":"Xin chào","history":[null]}"""
            ];

            foreach (var payload in payloads)
            {
                using var response = await client.PostAsync(ChatEndpoint, JsonBody(payload));
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
                Assert.Contains("application/problem+json", response.Content.Headers.ContentType?.ToString());

                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                Assert.Equal("VALIDATION_ERROR", doc.RootElement.GetProperty("code").GetString());
            }

            Assert.Empty(stub.Requests);
        }
        finally
        {
            client.Dispose();
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    [Fact]
    public async Task PostChat_ExceedingRateLimit_Returns429ProblemJsonWithRetryAfterAndCors()
    {
        var (app, client, _) = await StartServerAsync(permitLimit: 2, windowSeconds: 60);
        try
        {
            async Task<HttpResponseMessage> SendWithOriginAsync(string text)
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, ChatEndpoint)
                {
                    Content = JsonBody(JsonSerializer.Serialize(new { message = text, history = Array.Empty<object>() }))
                };
                req.Headers.Add("Origin", FrontendOrigin);
                return await client.SendAsync(req);
            }

            using var r1 = await SendWithOriginAsync("Câu 1");
            using var r2 = await SendWithOriginAsync("Câu 2");
            using var r3 = await SendWithOriginAsync("Câu 3");

            Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
            Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, r3.StatusCode);
            Assert.Contains("application/problem+json", r3.Content.Headers.ContentType?.ToString());
            Assert.True(r3.Headers.Contains("Retry-After"));
            Assert.Equal(FrontendOrigin, r3.Headers.GetValues("Access-Control-Allow-Origin").Single());

            using var doc = JsonDocument.Parse(await r3.Content.ReadAsStringAsync());
            Assert.Equal("CHAT_RATE_LIMITED", doc.RootElement.GetProperty("code").GetString());
        }
        finally
        {
            client.Dispose();
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    [Theory]
    [InlineData(ChatFailure.NotConfigured, HttpStatusCode.ServiceUnavailable, "CHAT_NOT_CONFIGURED")]
    [InlineData(ChatFailure.InvalidApiKey, HttpStatusCode.ServiceUnavailable, "CHAT_INVALID_KEY")]
    [InlineData(ChatFailure.QuotaExceeded, HttpStatusCode.TooManyRequests, "CHAT_QUOTA_EXCEEDED")]
    [InlineData(ChatFailure.Timeout, HttpStatusCode.GatewayTimeout, "CHAT_TIMEOUT")]
    [InlineData(ChatFailure.Network, HttpStatusCode.BadGateway, "CHAT_NETWORK_ERROR")]
    [InlineData(ChatFailure.EmptyReply, HttpStatusCode.BadGateway, "CHAT_EMPTY_REPLY")]
    [InlineData(ChatFailure.Upstream, HttpStatusCode.BadGateway, "CHAT_UPSTREAM_ERROR")]
    public async Task PostChat_MapsServiceFailuresToExpectedHttpAndCode(
        ChatFailure failure,
        HttpStatusCode expectedStatus,
        string expectedCode)
    {
        var (app, client, stub) = await StartServerAsync();
        try
        {
            stub.Failure = failure;
            using var response = await client.PostAsJsonAsync(ChatEndpoint, new
            {
                message = "Xin chào",
                history = Array.Empty<object>()
            });

            Assert.Equal(expectedStatus, response.StatusCode);
            Assert.Contains("application/problem+json", response.Content.Headers.ContentType?.ToString());

            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(expectedCode, doc.RootElement.GetProperty("code").GetString());
        }
        finally
        {
            client.Dispose();
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }
}
