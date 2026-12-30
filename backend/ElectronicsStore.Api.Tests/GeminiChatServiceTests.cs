using System.Net;
using System.Text;
using System.Text.Json;
using ElectronicsStore.Api.Dtos.Chat;
using ElectronicsStore.Api.Services.Chat;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ElectronicsStore.Api.Tests;

/// <summary>Test GeminiChatService bằng HttpMessageHandler giả, không gọi Gemini thật và không cần khóa thật.</summary>
public sealed class GeminiChatServiceTests
{
    private const string FakeKey = "test-key-not-real";

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastRequest = request;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return await respond(request, ct);
        }
    }

    private static (GeminiChatService Service, StubHandler Handler) Create(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond, string? apiKey = FakeKey, int timeoutSeconds = 5)
    {
        var handler = new StubHandler(respond);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/v1beta/") };
        var options = Options.Create(new GeminiOptions { ApiKey = apiKey, Model = "test-model", TimeoutSeconds = timeoutSeconds });
        return (new GeminiChatService(http, options, NullLogger<GeminiChatService>.Instance), handler);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private const string OkReply = """
        {"candidates":[{"content":{"role":"model","parts":[{"text":"Bạn nên chọn laptop 16GB RAM."}]},"finishReason":"STOP"}]}
        """;

    [Fact]
    public async Task ReturnsReplyAndSendsKeyInHeaderNotUrl()
    {
        var (service, handler) = Create((_, _) => Task.FromResult(Json(HttpStatusCode.OK, OkReply)));

        var reply = await service.GetReplyAsync(new ChatRequest { Message = "Laptop học lập trình?" }, CancellationToken.None);

        Assert.Equal("Bạn nên chọn laptop 16GB RAM.", reply);
        Assert.Equal("https://example.test/v1beta/models/test-model:generateContent", handler.LastRequest!.RequestUri!.ToString());
        Assert.Equal(FakeKey, handler.LastRequest.Headers.GetValues("x-goog-api-key").Single());
        Assert.DoesNotContain(FakeKey, handler.LastRequest.RequestUri.ToString());
    }

    [Fact]
    public async Task MapsHistoryRolesAndEndsWithUserMessage()
    {
        var (service, handler) = Create((_, _) => Task.FromResult(Json(HttpStatusCode.OK, OkReply)));
        var request = new ChatRequest
        {
            Message = "Còn máy nào rẻ hơn không?",
            History =
            [
                new ChatHistoryItem { Role = "user", Content = "Tư vấn điện thoại chụp ảnh đẹp" },
                new ChatHistoryItem { Role = "assistant", Content = "Bạn tham khảo các máy camera tốt." }
            ]
        };

        await service.GetReplyAsync(request, CancellationToken.None);

        using var doc = JsonDocument.Parse(handler.LastBody!);
        var contents = doc.RootElement.GetProperty("contents");
        Assert.Equal(3, contents.GetArrayLength());
        Assert.Equal("user", contents[0].GetProperty("role").GetString());
        Assert.Equal("model", contents[1].GetProperty("role").GetString());
        Assert.Equal("user", contents[2].GetProperty("role").GetString());
        Assert.Equal("Còn máy nào rẻ hơn không?", contents[2].GetProperty("parts")[0].GetProperty("text").GetString());
        Assert.True(doc.RootElement.TryGetProperty("system_instruction", out _));
    }

    [Fact]
    public async Task MissingKeyThrowsNotConfiguredWithoutCallingGemini()
    {
        var (service, handler) = Create((_, _) => Task.FromResult(Json(HttpStatusCode.OK, OkReply)), apiKey: "");

        var ex = await Assert.ThrowsAsync<ChatServiceException>(() =>
            service.GetReplyAsync(new ChatRequest { Message = "Xin chào" }, CancellationToken.None));

        Assert.Equal(ChatFailure.NotConfigured, ex.Failure);
        Assert.Null(handler.LastRequest);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, """{"error":{"status":"INVALID_ARGUMENT","details":[{"reason":"API_KEY_INVALID"}]}}""", ChatFailure.InvalidApiKey)]
    [InlineData(HttpStatusCode.Forbidden, "{}", ChatFailure.InvalidApiKey)]
    [InlineData(HttpStatusCode.TooManyRequests, "{}", ChatFailure.QuotaExceeded)]
    [InlineData(HttpStatusCode.InternalServerError, "{}", ChatFailure.Upstream)]
    [InlineData(HttpStatusCode.OK, """{"candidates":[]}""", ChatFailure.EmptyReply)]
    public async Task MapsGeminiErrors(HttpStatusCode status, string body, ChatFailure expected)
    {
        var (service, _) = Create((_, _) => Task.FromResult(Json(status, body)));

        var ex = await Assert.ThrowsAsync<ChatServiceException>(() =>
            service.GetReplyAsync(new ChatRequest { Message = "Xin chào" }, CancellationToken.None));

        Assert.Equal(expected, ex.Failure);
        Assert.DoesNotContain(FakeKey, ex.Message);
    }

    [Fact]
    public async Task NetworkErrorThrowsNetwork()
    {
        var (service, _) = Create((_, _) => throw new HttpRequestException("no route"));

        var ex = await Assert.ThrowsAsync<ChatServiceException>(() =>
            service.GetReplyAsync(new ChatRequest { Message = "Xin chào" }, CancellationToken.None));

        Assert.Equal(ChatFailure.Network, ex.Failure);
    }

    [Fact]
    public async Task SlowGeminiThrowsTimeout()
    {
        var (service, _) = Create(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return Json(HttpStatusCode.OK, OkReply);
        }, timeoutSeconds: 1);

        var ex = await Assert.ThrowsAsync<ChatServiceException>(() =>
            service.GetReplyAsync(new ChatRequest { Message = "Xin chào" }, CancellationToken.None));

        Assert.Equal(ChatFailure.Timeout, ex.Failure);
    }

    [Fact]
    public async Task StripsMarkdownBecauseWidgetShowsPlainText()
    {
        const string markdown = """
            {"candidates":[{"content":{"role":"model","parts":[{"text":"## Gợi ý\n*   **Lenovo IdeaPad Slim 5:** pin **6 - 8 tiếng**\n* **Asus Vivobook:** màn OLED"}]}}]}
            """;
        var (service, _) = Create((_, _) => Task.FromResult(Json(HttpStatusCode.OK, markdown)));

        var reply = await service.GetReplyAsync(new ChatRequest { Message = "Máy nào pin lâu?" }, CancellationToken.None);

        Assert.Equal("Gợi ý\n- Lenovo IdeaPad Slim 5: pin 6 - 8 tiếng\n- Asus Vivobook: màn OLED", reply);
    }

    // ===== Bổ sung theo review PR #105 =====

    [Fact]
    public async Task NullHistoryItemsAreSkippedInsteadOfCrashing()
    {
        var (service, handler) = Create((_, _) => Task.FromResult(Json(HttpStatusCode.OK, OkReply)));
        var request = new ChatRequest
        {
            Message = "Xin chào",
            History = [null!, new ChatHistoryItem { Role = "user", Content = "Tư vấn tai nghe" }, null!]
        };

        await service.GetReplyAsync(request, CancellationToken.None);

        using var doc = JsonDocument.Parse(handler.LastBody!);
        var contents = doc.RootElement.GetProperty("contents");
        Assert.Equal(1, contents.GetArrayLength()); // tin "user" trong history và câu hỏi mới được gộp vào 1 lượt
        Assert.Equal(2, contents[0].GetProperty("parts").GetArrayLength());
    }

    [Fact]
    public async Task HistoryStartingWithAssistantIsDropped()
    {
        var (service, handler) = Create((_, _) => Task.FromResult(Json(HttpStatusCode.OK, OkReply)));
        var request = new ChatRequest
        {
            Message = "Còn mẫu nào khác?",
            History =
            [
                new ChatHistoryItem { Role = "assistant", Content = "Chào bạn, mình có thể giúp gì?" },
                new ChatHistoryItem { Role = "user", Content = "Tư vấn điện thoại" },
                new ChatHistoryItem { Role = "assistant", Content = "Bạn tham khảo vài mẫu sau." }
            ]
        };

        await service.GetReplyAsync(request, CancellationToken.None);

        using var doc = JsonDocument.Parse(handler.LastBody!);
        var contents = doc.RootElement.GetProperty("contents");
        Assert.Equal(3, contents.GetArrayLength());
        Assert.Equal("user", contents[0].GetProperty("role").GetString());
        Assert.Equal("Tư vấn điện thoại", contents[0].GetProperty("parts")[0].GetProperty("text").GetString());
    }

    [Fact]
    public async Task ThoughtPartsAreNotReturnedToCustomer()
    {
        const string withThought = """
            {"candidates":[{"content":{"role":"model","parts":[{"text":"Suy nghĩ nội bộ","thought":true},{"text":"Câu trả lời cho khách"}]}}]}
            """;
        var (service, _) = Create((_, _) => Task.FromResult(Json(HttpStatusCode.OK, withThought)));

        var reply = await service.GetReplyAsync(new ChatRequest { Message = "Xin chào" }, CancellationToken.None);

        Assert.Equal("Câu trả lời cho khách", reply);
    }

    [Fact]
    public async Task KeepsHashNumberButStripsMarkdownHeading()
    {
        const string text = """
            {"candidates":[{"content":{"role":"model","parts":[{"text":"### Gợi ý\n#1 bán chạy: Lenovo IdeaPad Slim 5"}]}}]}
            """;
        var (service, _) = Create((_, _) => Task.FromResult(Json(HttpStatusCode.OK, text)));

        var reply = await service.GetReplyAsync(new ChatRequest { Message = "Máy nào bán chạy?" }, CancellationToken.None);

        Assert.Equal("Gợi ý\n#1 bán chạy: Lenovo IdeaPad Slim 5", reply);
    }

    [Fact]
    public async Task EmptyModelThrowsNotConfigured()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(Json(HttpStatusCode.OK, OkReply)));
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/v1beta/") };
        var options = Options.Create(new GeminiOptions { ApiKey = FakeKey, Model = " " });
        var service = new GeminiChatService(http, options, NullLogger<GeminiChatService>.Instance);

        var ex = await Assert.ThrowsAsync<ChatServiceException>(() =>
            service.GetReplyAsync(new ChatRequest { Message = "Xin chào" }, CancellationToken.None));

        Assert.Equal(ChatFailure.NotConfigured, ex.Failure);
        Assert.Null(handler.LastRequest);
    }

    /// <summary>Body trả về chậm: dùng để giả lập Gemini trả 400 rồi treo khi gửi nội dung lỗi.</summary>
    private sealed class HangingContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) =>
            SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context, CancellationToken cancellationToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(30), cancellationToken);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    [Fact]
    public async Task HangingErrorBodyStillTimesOut()
    {
        var (service, _) = Create(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new HangingContent() }),
            timeoutSeconds: 1);

        var started = DateTime.UtcNow;
        var ex = await Assert.ThrowsAsync<ChatServiceException>(() =>
            service.GetReplyAsync(new ChatRequest { Message = "Xin chào" }, CancellationToken.None));

        Assert.Equal(ChatFailure.Timeout, ex.Failure);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(10));
    }

    private sealed class NeverCalledChatService : IChatService
    {
        public Task<string> GetReplyAsync(ChatRequest request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Không được gọi Gemini khi request không hợp lệ.");
    }

    [Fact]
    public async Task ControllerRejectsNullHistoryItemWith400()
    {
        var controller = new ElectronicsStore.Api.Controllers.ChatController(new NeverCalledChatService());
        var request = new ChatRequest { Message = "Xin chào", History = [null!] };

        var result = await controller.Post(request, CancellationToken.None);

        var problem = Assert.IsType<Microsoft.AspNetCore.Mvc.ObjectResult>(result);
        Assert.Equal(400, problem.StatusCode);
    }

    // ===== Audit P2-7, P2-8 =====

    [Theory]
    [InlineData("2**3 = 8, 2**4 = 16", "2**3 = 8, 2**4 = 16")]
    [InlineData("Hàm __init__ trong Python", "Hàm __init__ trong Python")]
    [InlineData("Màn 5 * 3 inch và 4 * 2 inch", "Màn 5 * 3 inch và 4 * 2 inch")]
    [InlineData("**Pin:** 5000 mAh, **sạc nhanh**.", "Pin: 5000 mAh, sạc nhanh.")]
    [InlineData("Máy này *rất nhẹ*, nên mua", "Máy này rất nhẹ, nên mua")]
    [InlineData("Lệnh `dotnet run` và dấu ` lẻ", "Lệnh dotnet run và dấu ` lẻ")]
    [InlineData("Xem [trang hãng](https://example.com/a) nhé", "Xem trang hãng (https://example.com/a) nhé")]
    [InlineData("> Lưu ý: kiểm tra bảo hành", "Lưu ý: kiểm tra bảo hành")]
    [InlineData("> 8GB RAM thì đủ dùng", "> 8GB RAM thì đủ dùng")]
    [InlineData("```bash\nnpm install\n```\nXong", "npm install\nXong")]
    [InlineData("+ Mục một\n  * Mục con", "- Mục một\n  - Mục con")]
    public void PlainTextRemovesPairedMarkdownButKeepsRealSymbols(string markdown, string expected) =>
        Assert.Equal(expected, GeminiChatService.ToPlainText(markdown));

    [Theory]
    [InlineData("khoa\nbi-xuong-dong")]
    [InlineData("khoá-có-dấu")]
    public async Task KeyWithInvalidCharactersIsReportedAsInvalidKey(string key)
    {
        var (service, handler) = Create((_, _) => Task.FromResult(Json(HttpStatusCode.OK, OkReply)), apiKey: key);

        var ex = await Assert.ThrowsAsync<ChatServiceException>(() =>
            service.GetReplyAsync(new ChatRequest { Message = "Xin chào" }, CancellationToken.None));

        Assert.Equal(ChatFailure.InvalidApiKey, ex.Failure);
        Assert.Null(handler.LastRequest);
        Assert.DoesNotContain(key, ex.Message);
    }

    [Fact]
    public async Task KeyPastedWithSurroundingWhitespaceStillWorks()
    {
        var (service, handler) = Create((_, _) => Task.FromResult(Json(HttpStatusCode.OK, OkReply)), apiKey: $" {FakeKey}\n");

        await service.GetReplyAsync(new ChatRequest { Message = "Xin chào" }, CancellationToken.None);

        Assert.Equal(FakeKey, handler.LastRequest!.Headers.GetValues("x-goog-api-key").Single());
    }

    [Theory]
    [InlineData("Gemini:Temperature", "2.5")]
    [InlineData("Gemini:MaxOutputTokens", "100000")]
    [InlineData("Gemini:BaseUrl", "https://example.test/v1beta/?key=abc")]
    public void InvalidGeminiSettingIsRejected(string key, string value)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [key] = value }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddStoreChat(config);
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<GeminiOptions>>().Value);
    }

    private sealed class CancelledChatService : IChatService
    {
        public Task<string> GetReplyAsync(ChatRequest request, CancellationToken cancellationToken) =>
            Task.FromCanceled<string>(cancellationToken);
    }

    [Fact]
    public async Task ControllerDoesNotReportServerErrorWhenCustomerLeaves()
    {
        var controller = new ElectronicsStore.Api.Controllers.ChatController(new CancelledChatService());

        var result = await controller.Post(new ChatRequest { Message = "Xin chào" }, new CancellationToken(canceled: true));

        Assert.Equal(499, Assert.IsType<Microsoft.AspNetCore.Mvc.StatusCodeResult>(result).StatusCode);
    }
}
