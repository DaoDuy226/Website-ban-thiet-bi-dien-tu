using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;

namespace ElectronicsStore.Api.Common;

public static class UrlExtensions
{
    /// <summary>
    /// Converts a relative image path into an absolute URL using the current request.
    /// Absolute URLs and null or empty values are preserved.
    /// </summary>
    public static string? ToAbsoluteUrl(
        this HttpRequest request,
        string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return url;

        if (!url.StartsWith('/') && Uri.TryCreate(url, UriKind.Absolute, out _))
            return url;

        var path = url.StartsWith('/')
            ? url
            : $"/{url}";

        // PathString mã hóa cả ? và #, nên tách phần đuôi (ví dụ ?v=2) ra và ghép lại nguyên vẹn
        var tailStart = path.IndexOfAny(['?', '#']);
        var tail = tailStart < 0 ? string.Empty : path[tailStart..];
        if (tailStart >= 0)
            path = path[..tailStart];

        return UriHelper.BuildAbsolute(
            request.Scheme,
            request.Host,
            request.PathBase,
            new PathString(path)) + tail;
    }
}
