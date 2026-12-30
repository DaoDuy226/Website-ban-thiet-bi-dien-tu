using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ElectronicsStore.Api.Dtos.Chat;
using Microsoft.Extensions.Options;

namespace ElectronicsStore.Api.Services.Chat;

public interface IChatService
{
    Task<string> GetReplyAsync(ChatRequest request, CancellationToken cancellationToken);
}

/// <summary>Lỗi khi gọi Gemini, controller đổi sang mã HTTP và mã lỗi tương ứng.</summary>
public sealed class ChatServiceException(ChatFailure failure, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public ChatFailure Failure { get; } = failure;
}

public enum ChatFailure
{
    NotConfigured,   // chưa đặt khóa
    InvalidApiKey,   // khóa sai, hết hạn hoặc bị chặn
    QuotaExceeded,   // Gemini báo 429 (hết hạn mức)
    Timeout,
    Network,
    Upstream,        // Gemini trả lỗi khác
    EmptyReply       // Gemini chặn nội dung hoặc không trả chữ
}

/// <summary>
/// Gọi Gemini REST API (generateContent). Khóa gửi qua header x-goog-api-key, không nằm trong URL
/// nên không lọt vào log request. Không bao giờ ghi khóa ra log.
/// </summary>
public sealed partial class GeminiChatService(
    HttpClient http,
    IOptions<GeminiOptions> options,
    ILogger<GeminiChatService> logger) : IChatService
{
    internal const string SystemPrompt =
        "Bạn là trợ lý tư vấn của cửa hàng bán thiết bị điện tử (điện thoại, laptop, máy tính bảng, phụ kiện). " +
        "Trả lời bằng tiếng Việt, ngắn gọn (dưới 200 từ), thân thiện, ưu tiên gạch đầu dòng khi so sánh. " +
        "Khung chat chỉ hiển thị văn bản thuần (plain text), vẫn viết hoa đúng chính tả: KHÔNG dùng Markdown (không dùng **, __, #, `); " +
        "gạch đầu dòng viết bằng \"- \" ở đầu dòng. " +
        "Chỉ tư vấn về chọn mua, so sánh thông số và cách dùng thiết bị điện tử. " +
        "Bạn KHÔNG có quyền truy cập tồn kho, giá hiện tại, đơn hàng hay thông tin tài khoản của khách: " +
        "nếu được hỏi, hãy nói khách xem trang sản phẩm, giỏ hàng hoặc mục Đơn hàng trên website. " +
        "Không hỏi và không ghi nhớ thông tin cá nhân (số điện thoại, địa chỉ, mật khẩu, số thẻ). " +
        "Từ chối lịch sự các câu hỏi không liên quan đến thiết bị điện tử.";

    private readonly GeminiOptions _options = options.Value;

    public async Task<string> GetReplyAsync(ChatRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new ChatServiceException(ChatFailure.NotConfigured, "Chưa cấu hình Gemini:ApiKey.");
        if (string.IsNullOrWhiteSpace(_options.Model))
            throw new ChatServiceException(ChatFailure.NotConfigured, "Chưa cấu hình Gemini:Model.");

        // Khóa dán thừa dấu cách, xuống dòng ở hai đầu thì cắt bỏ. Khóa có ký tự lạ ở giữa thì header HTTP
        // không nhận và sẽ thành lỗi 500, nên báo khóa sai ngay tại đây.
        var apiKey = _options.ApiKey.Trim();
        if (apiKey.Any(c => c is <= ' ' or > '~'))
            throw new ChatServiceException(ChatFailure.InvalidApiKey, "Khóa Gemini chứa ký tự không hợp lệ.");

        var body = BuildRequest(request);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _options.TimeoutSeconds)));

        using var message = new HttpRequestMessage(HttpMethod.Post,
            $"models/{Uri.EscapeDataString(_options.Model)}:generateContent")
        {
            Content = JsonContent.Create(body)
        };
        message.Headers.Add("x-goog-api-key", apiKey);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Gemini không trả lời trong {Seconds} giây.", _options.TimeoutSeconds);
            throw new ChatServiceException(ChatFailure.Timeout, "Gemini phản hồi quá lâu.", ex);
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning("Không kết nối được Gemini: {Error}", ex.Message);
            throw new ChatServiceException(ChatFailure.Network, "Không kết nối được Gemini.", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                // Chỉ log mã trạng thái, không log body (có thể chứa thông tin cấu hình) và không log khóa.
                logger.LogWarning("Gemini trả lỗi HTTP {Status}.", (int)response.StatusCode);
                bool invalidKey;
                try
                {
                    // Dùng timeoutCts.Token: HttpClient không có timeout riêng, nếu Gemini trả 400 rồi treo
                    // khi gửi body thì vẫn bị cắt sau TimeoutSeconds.
                    invalidKey = response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                        || (response.StatusCode == HttpStatusCode.BadRequest
                            && await IsInvalidKeyAsync(response, timeoutCts.Token));
                }
                catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new ChatServiceException(ChatFailure.Timeout, "Gemini phản hồi quá lâu.", ex);
                }
                if (invalidKey)
                    throw new ChatServiceException(ChatFailure.InvalidApiKey, "Khóa Gemini không hợp lệ.");

                throw response.StatusCode switch
                {
                    HttpStatusCode.TooManyRequests =>
                        new ChatServiceException(ChatFailure.QuotaExceeded, "Gemini báo hết hạn mức."),
                    _ => new ChatServiceException(ChatFailure.Upstream, $"Gemini trả lỗi {(int)response.StatusCode}.")
                };
            }

            GenerateContentResponse? result;
            try
            {
                result = await response.Content.ReadFromJsonAsync<GenerateContentResponse>(timeoutCts.Token);
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw new ChatServiceException(ChatFailure.Timeout, "Gemini phản hồi quá lâu.", ex);
            }
            catch (System.Text.Json.JsonException ex)
            {
                throw new ChatServiceException(ChatFailure.Upstream, "Gemini trả dữ liệu không đọc được.", ex);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException)
            {
                throw new ChatServiceException(ChatFailure.Network, "Mất kết nối khi đang nhận câu trả lời.", ex);
            }

            var text = ExtractText(result);
            if (string.IsNullOrWhiteSpace(text))
                throw new ChatServiceException(ChatFailure.EmptyReply, "Gemini không trả nội dung.");

            return ToPlainText(text);
        }
    }

    internal GenerateContentRequest BuildRequest(ChatRequest request)
    {
        var contents = new List<GeminiContent>();
        foreach (var item in request.History ?? [])
        {
            if (item is null || string.IsNullOrWhiteSpace(item.Content)) continue;
            var role = item.Role == "assistant" ? "model" : "user";

            // Gemini cần các lượt xen kẽ; gộp các tin liên tiếp cùng role thành một lượt.
            if (contents.Count > 0 && contents[^1].Role == role)
                contents[^1].Parts.Add(new GeminiPart(item.Content.Trim()));
            else
                contents.Add(new GeminiContent(role, [new GeminiPart(item.Content.Trim())]));
        }

        // Lượt hội thoại phải bắt đầu bằng "user".
        while (contents.Count > 0 && contents[0].Role != "user")
            contents.RemoveAt(0);

        if (contents.Count > 0 && contents[^1].Role == "user")
            contents[^1].Parts.Add(new GeminiPart(request.Message.Trim()));
        else
            contents.Add(new GeminiContent("user", [new GeminiPart(request.Message.Trim())]));

        return new GenerateContentRequest(
            new GeminiSystemInstruction([new GeminiPart(SystemPrompt)]),
            contents,
            new GeminiGenerationConfig(_options.Temperature, _options.MaxOutputTokens));
    }

    internal static string? ExtractText(GenerateContentResponse? result)
    {
        var parts = result?.Candidates?.FirstOrDefault()?.Content?.Parts;
        if (parts is null) return null;
        return string.Concat(parts.Where(p => p.Thought != true).Select(p => p.Text));
    }

    /// <summary>
    /// Widget StoreChat hiển thị chữ thô, nên bỏ ký hiệu Markdown phòng khi model vẫn dùng.
    /// Chỉ bỏ ký hiệu đi thành cặp, bao quanh chữ. Ký hiệu đứng lẻ được giữ vì có thể là nội dung thật:
    /// "2**3", "__init__", "#1 bán chạy", "> 8GB RAM", "5 * 3".
    /// </summary>
    internal static string ToPlainText(string text)
    {
        var lines = new List<string>();
        foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            var trimmed = raw.TrimStart();
            if (CodeFencePattern().IsMatch(trimmed)) continue;   // dòng ``` mở hoặc đóng khối code

            var indent = raw[..(raw.Length - trimmed.Length)];
            trimmed = QuotePattern().Replace(trimmed, "");
            trimmed = HeadingPattern().Replace(trimmed, "");
            trimmed = BulletPattern().Replace(trimmed, "- ");
            lines.Add(indent + StripInline(trimmed));
        }
        return string.Join('\n', lines).Trim();
    }

    private static string StripInline(string line)
    {
        line = InlineCodePattern().Replace(line, "$1");
        line = LinkPattern().Replace(line, m =>
            m.Groups[1].Value == m.Groups[2].Value ? m.Groups[2].Value : $"{m.Groups[1].Value} ({m.Groups[2].Value})");
        line = BoldPattern().Replace(line, "$1");
        return ItalicPattern().Replace(line, "$1");
    }

    [GeneratedRegex("^```[^`]*$")]
    private static partial Regex CodeFencePattern();

    // "> trích dẫn" nhưng giữ "> 8GB RAM" (lớn hơn 8GB)
    [GeneratedRegex(@"^>\s+(?!\d)")]
    private static partial Regex QuotePattern();

    // Cần khoảng trắng sau dấu #, nên "#1 bán chạy" được giữ
    [GeneratedRegex(@"^#{1,6}\s+")]
    private static partial Regex HeadingPattern();

    [GeneratedRegex(@"^[*+]\s+")]
    private static partial Regex BulletPattern();

    [GeneratedRegex("`([^`]+)`")]
    private static partial Regex InlineCodePattern();

    [GeneratedRegex(@"!?\[([^\[\]]+)\]\((https?://[^\s()]+)\)")]
    private static partial Regex LinkPattern();

    // Dấu mở không dính sau chữ/số, dấu đóng không dính trước chữ/số, bên trong không bắt đầu hay kết thúc bằng khoảng trắng
    [GeneratedRegex(@"(?<![\w*])\*\*(?=[^\s*])(.+?)(?<=[^\s*])\*\*(?![\w*])")]
    private static partial Regex BoldPattern();

    [GeneratedRegex(@"(?<![\w*])\*(?=[^\s*])([^*]+)(?<=[^\s*])\*(?![\w*])")]
    private static partial Regex ItalicPattern();

    private static async Task<bool> IsInvalidKeyAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            // Thông báo lỗi của Gemini rất ngắn. Quá 64 KB thì ngừng đọc (ném HttpRequestException), coi như không phải lỗi khóa
            await response.Content.LoadIntoBufferAsync(64 * 1024, ct);
            var raw = await response.Content.ReadAsStringAsync(ct);
            return raw.Contains("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase)
                || raw.Contains("API key not valid", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return false;
        }
    }
}

// ===== Kiểu JSON của Gemini REST API =====

internal sealed record GenerateContentRequest(
    [property: JsonPropertyName("system_instruction")] GeminiSystemInstruction SystemInstruction,
    [property: JsonPropertyName("contents")] List<GeminiContent> Contents,
    [property: JsonPropertyName("generationConfig")] GeminiGenerationConfig GenerationConfig);

internal sealed record GeminiSystemInstruction(
    [property: JsonPropertyName("parts")] List<GeminiPart> Parts);

internal sealed record GeminiContent(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("parts")] List<GeminiPart> Parts);

internal sealed record GeminiPart(
    [property: JsonPropertyName("text")] string? Text,
    [property: JsonPropertyName("thought"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Thought = null);

internal sealed record GeminiGenerationConfig(
    [property: JsonPropertyName("temperature")] double Temperature,
    [property: JsonPropertyName("maxOutputTokens")] int MaxOutputTokens);

internal sealed record GenerateContentResponse(
    [property: JsonPropertyName("candidates")] List<GeminiCandidate>? Candidates);

internal sealed record GeminiCandidate(
    [property: JsonPropertyName("content")] GeminiContent? Content,
    [property: JsonPropertyName("finishReason")] string? FinishReason);
