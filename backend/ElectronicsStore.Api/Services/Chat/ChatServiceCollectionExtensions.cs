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
            .Validate(o => Uri.TryCreate(o.BaseUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
                    && uri.Query.Length == 0 && uri.Fragment.Length == 0,
                "Gemini:BaseUrl phải là URL https đầy đủ, không kèm phần ?... hoặc #....")
            .Validate(o => o.TimeoutSeconds is >= 1 and <= 120, "Gemini:TimeoutSeconds phải trong khoảng 1-120.")
            .Validate(o => o.MaxOutputTokens is >= 1 and <= 8192, "Gemini:MaxOutputTokens phải trong khoảng 1-8192.")
            .Validate(o => o.Temperature is >= 0 and <= 2, "Gemini:Temperature phải trong khoảng 0-2.")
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
            // Chính sách này chỉ đánh dấu endpoint chat, việc đếm nằm ở GlobalLimiter bên dưới.
            options.AddPolicy(ChatRateLimitPolicy, _ => RateLimitPartition.GetNoLimiter(""));

            // Đếm theo IP trước, còn lượt mới tính vào trần chung của cả website. Đúng thứ tự này thì một máy
            // gửi liên tục chỉ bị chặn chính nó, không dùng hết lượt của khách khác. Trần chung giữ hạn mức
            // của khóa Gemini khi nhiều máy cùng hỏi.
            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                CreateChatLimiter(limit.PermitLimit, limit.WindowSeconds,
                    httpContext => httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                CreateChatLimiter(limit.GlobalPermitLimit, limit.WindowSeconds, _ => "website"));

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

    /// <summary>Bộ đếm chỉ áp dụng cho endpoint chat, các API khác không bị tính.</summary>
    private static PartitionedRateLimiter<HttpContext> CreateChatLimiter(
        int permitLimit, int windowSeconds, Func<HttpContext, string> partitionKey) =>
        PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            httpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == ChatRateLimitPolicy
                ? RateLimitPartition.GetFixedWindowLimiter(partitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Math.Max(1, permitLimit),
                    Window = TimeSpan.FromSeconds(Math.Max(1, windowSeconds)),
                    QueueLimit = 0
                })
                : RateLimitPartition.GetNoLimiter("khong-gioi-han"));
}
