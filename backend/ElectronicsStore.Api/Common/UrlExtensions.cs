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

        return UriHelper.BuildAbsolute(
            request.Scheme,
            request.Host,
            request.PathBase,
            new PathString(path));
    }
}
