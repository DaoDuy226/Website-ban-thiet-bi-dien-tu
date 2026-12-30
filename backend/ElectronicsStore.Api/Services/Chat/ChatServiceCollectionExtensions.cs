using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace ElectronicsStore.Api.Services.Chat;

public static class ChatServiceCollectionExtensions
{
    /// <summary>Tên chính sách rate limit dùng cho POST /api/chat.</summary>
    public const string ChatRateLimitPolicy = "chat";

    /// <summary>
    /// Đăng ký Gemini (HttpClient + options) và giới hạn số câu hỏi theo IP.
    /// Lưu ý deploy: rate limit dựa trên RemoteIpAddress. Proxy chạy ở máy khác phải khai báo trong
    /// "ForwardedHeaders" (xem ForwardedHeadersExtensions), nếu không mọi người dùng chung một hạn mức.
    /// </summary>
    public static IServiceCollection AddStoreChat(this IServiceCollection services, IConfiguration config)
    {
        // Kiểm tra cấu hình ngay khi khởi động: sai Model/BaseUrl/Timeout thì báo lỗi rõ ràng thay vì lỗi lúc có người chat.
        // ApiKey KHÔNG bắt buộc ở đây để máy chưa có khóa vẫn chạy được các API khác (chat trả 503).
        services.AddOptions<GeminiOptions>()
            .BindConfiguration(GeminiOptions.SectionName)
            .Validate(o => !string.IsNullOrWhiteSpace(o.Model), "Gemini:Model không được để trống.")
            .Validate(o => Uri.TryCreate(o.BaseUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps,
                "Gemini:BaseUrl phải là URL https đầy đủ.")
            .Validate(o => o.TimeoutSeconds is >= 1 and <= 120, "Gemini:TimeoutSeconds phải trong khoảng 1-120.")
            .Validate(o => o.MaxOutputTokens > 0, "Gemini:MaxOutputTokens phải lớn hơn 0.")
            .ValidateOnStart();

        services.AddHttpClient<IChatService, GeminiChatService>((sp, http) =>
        {
            var baseUrl = sp.GetRequiredService<IOptions<GeminiOptions>>().Value.BaseUrl;
            http.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
            // Timeout thật do GeminiOptions.TimeoutSeconds quản lý trong service.
            http.Timeout = Timeout.InfiniteTimeSpan;
        });

        var limit = config.GetSection(ChatRateLimitOptions.SectionName).Get<ChatRateLimitOptions>()
                    ?? new ChatRateLimitOptions();

        services.AddRateLimiter(options =>
        {
            options.AddPolicy(ChatRateLimitPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = Math.Max(1, limit.PermitLimit),
                        Window = TimeSpan.FromSeconds(Math.Max(1, limit.WindowSeconds)),
                        QueueLimit = 0
                    }));

            options.OnRejected = async (context, ct) =>
            {
                var response = context.HttpContext.Response;
                response.StatusCode = StatusCodes.Status429TooManyRequests;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();

                const string message = "Bạn hỏi hơi nhanh, vui lòng thử lại sau ít phút.";
                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too Many Requests",
                    Detail = message,
                    Extensions = { ["code"] = "CHAT_RATE_LIMITED", ["message"] = message }
                };
                await response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null,
                    "application/problem+json", ct);
            };
        });

        return services;
    }
}
