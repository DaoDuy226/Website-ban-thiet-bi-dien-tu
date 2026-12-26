using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ElectronicsStore.Api.Services.Chat;

public static class ChatServiceCollectionExtensions
{
    /// <summary>Tên chính sách rate limit dùng cho POST /api/chat.</summary>
    public const string ChatRateLimitPolicy = "chat";

    /// <summary>Đăng ký Gemini (HttpClient + options) và giới hạn số câu hỏi theo IP.</summary>
    public static IServiceCollection AddStoreChat(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<GeminiOptions>().BindConfiguration(GeminiOptions.SectionName);

        services.AddHttpClient<IChatService, GeminiChatService>((sp, http) =>
        {
            var baseUrl = config[$"{GeminiOptions.SectionName}:BaseUrl"];
            http.BaseAddress = new Uri(string.IsNullOrWhiteSpace(baseUrl)
                ? "https://generativelanguage.googleapis.com/v1beta/"
                : baseUrl.TrimEnd('/') + "/");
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
