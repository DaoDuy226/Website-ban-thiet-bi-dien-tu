using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace ElectronicsStore.Api.Extensions;

public static class ForwardedHeadersExtensions
{
    public const string SectionName = "ForwardedHeaders";

    /// <summary>
    /// Khi web chạy sau proxy (ngrok, Cloudflare, Nginx...), mọi request đều đến từ IP của proxy. Proxy ghi IP và
    /// giao thức thật của khách vào header X-Forwarded-For, X-Forwarded-Proto.
    /// Chỉ tin header này khi request đến từ proxy đã biết, vì ai cũng có thể tự gửi header giả.
    /// Proxy chạy cùng máy (127.0.0.1, ::1) được tin sẵn. Proxy ở máy khác thì khai báo trong cấu hình:
    /// ForwardedHeaders:KnownProxies (danh sách IP), ForwardedHeaders:KnownNetworks (ví dụ "10.0.0.0/8"),
    /// ForwardedHeaders:ForwardLimit (số lớp proxy, mặc định 1).
    /// </summary>
    public static IServiceCollection AddTrustedForwardedHeaders(this IServiceCollection services, IConfiguration config)
    {
        var section = config.GetSection(SectionName);
        var proxies = (section.GetSection("KnownProxies").Get<string[]>() ?? [])
            .Select(value => IPAddress.TryParse(value, out var address)
                ? address
                : throw new InvalidOperationException($"ForwardedHeaders:KnownProxies có IP không hợp lệ: \"{value}\"."))
            .ToList();
        var networks = (section.GetSection("KnownNetworks").Get<string[]>() ?? [])
            .Select(value => System.Net.IPNetwork.TryParse(value, out var network)
                ? network
                : throw new InvalidOperationException($"ForwardedHeaders:KnownNetworks có dải mạng không hợp lệ: \"{value}\"."))
            .ToList();
        var forwardLimit = section.GetValue("ForwardLimit", 1);
        if (forwardLimit < 1)
        {
            throw new InvalidOperationException("ForwardedHeaders:ForwardLimit phải từ 1 trở lên.");
        }

        return services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = forwardLimit;
            proxies.ForEach(options.KnownProxies.Add);
            networks.ForEach(options.KnownIPNetworks.Add);
        });
    }
}
