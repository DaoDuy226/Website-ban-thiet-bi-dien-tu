using System.Globalization;
using System.Threading.RateLimiting;
using ElectronicsStore.Api.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ElectronicsStore.Api.Extensions;

/// <summary>Giới hạn số lần gọi đăng nhập, đăng ký của mỗi địa chỉ IP, mục "Auth:RateLimit" trong appsettings.</summary>
public sealed class AuthRateLimitOptions
{
    public const string SectionName = "Auth:RateLimit";

    public int LoginPermitLimit { get; set; } = 10;
    public int RegisterPermitLimit { get; set; } = 5;
    public int WindowSeconds { get; set; } = 60;
}

public static class AuthRateLimiting
{
    public const string LoginPolicy = "auth-login";
    public const string RegisterPolicy = "auth-register";

    public static IServiceCollection AddAuthRateLimit(this IServiceCollection services, IConfiguration config)
    {
        var limit = config.GetSection(AuthRateLimitOptions.SectionName).Get<AuthRateLimitOptions>()
                    ?? new AuthRateLimitOptions();
        var window = TimeSpan.FromSeconds(Math.Max(1, limit.WindowSeconds));

        return services.AddRateLimiter(options =>
        {
            options.AddPolicy(LoginPolicy, new PerIpPolicy(limit.LoginPermitLimit, window));
            options.AddPolicy(RegisterPolicy, new PerIpPolicy(limit.RegisterPermitLimit, window));
        });
    }

    /// <summary>Có OnRejected riêng để không trả nhầm mã lỗi của chat (OnRejected chung nằm ở AddStoreChat).</summary>
    private sealed class PerIpPolicy(int permitLimit, TimeSpan window) : IRateLimiterPolicy<string>
    {
        public RateLimitPartition<string> GetPartition(HttpContext httpContext) =>
            RateLimitPartition.GetFixedWindowLimiter(
                httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Math.Max(1, permitLimit),
                    Window = window,
                    QueueLimit = 0
                });

        public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected { get; } = async (context, ct) =>
        {
            var response = context.HttpContext.Response;
            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            {
                response.Headers.RetryAfter =
                    ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
            }

            var result = ApiProblem.Create(StatusCodes.Status429TooManyRequests, "AUTH_RATE_LIMITED",
                "Bạn thao tác quá nhiều lần. Vui lòng thử lại sau ít phút.");
            response.StatusCode = StatusCodes.Status429TooManyRequests;
            await response.WriteAsJsonAsync((ProblemDetails)result.Value!,
                (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json", ct);
        };
    }
}
