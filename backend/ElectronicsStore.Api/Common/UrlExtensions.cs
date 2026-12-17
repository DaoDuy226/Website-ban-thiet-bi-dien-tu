using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;

namespace ElectronicsStore.Api.Common;

public static class UrlExtensions
{
    public static string? ToAbsoluteUrl(
        this HttpRequest request,
        string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return url;

        if (Uri.TryCreate(url, UriKind.Absolute, out _))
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