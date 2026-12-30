using System.Text.RegularExpressions;

namespace ElectronicsStore.Api.Services;

/// <summary>
/// Quy tắc cho mọi trường URL ảnh (logo hãng, ảnh sản phẩm, ảnh biến thể, banner).
/// Hợp lệ: "path" trả về khi upload (/uploads/{thư mục}/{tên file}) hoặc link http(s) đầy đủ.
/// </summary>
public static class ImageUrlPolicy
{
    public const string InvalidMessage =
        "Ảnh không hợp lệ. Dùng \"path\" trả về khi upload (bắt đầu bằng /uploads/) hoặc link http(s)://.";

    // Một thư mục đã biết + một tên file đơn giản: không có "..", "//", dấu \, query hay thư mục con
    private static readonly Regex LocalPath = new(
        @"\A/uploads/(?<folder>products|brands|variants|banners|misc)/[A-Za-z0-9_-]+(\.[A-Za-z0-9_-]+)+\z",
        RegexOptions.CultureInvariant);

    public static bool IsLocal(string? url) => url is not null && LocalPath.IsMatch(url);

    /// <summary>Ảnh upload nằm đúng một trong các thư mục cho trước.</summary>
    public static bool IsLocalIn(string? url, IReadOnlyCollection<string> folders)
    {
        if (url is null)
        {
            return false;
        }
        var match = LocalPath.Match(url);
        return match.Success && folders.Contains(match.Groups["folder"].Value);
    }

    /// <summary>
    /// Kiểm tra và đưa về dạng lưu DB. Link tuyệt đối trỏ về chính server này
    /// (form sửa gửi lại URL mà API vừa trả) được đổi về /uploads/... để so sánh và dọn file đúng.
    /// </summary>
    public static bool TryNormalize(string value, HostString host, PathString pathBase, out string normalized)
    {
        normalized = value.Trim();

        if (normalized.StartsWith('/'))
        {
            return LocalPath.IsMatch(normalized);   // chặn luôn "//evil.com/a.png"
        }

        if (normalized.Contains('\\')
            || !Uri.TryCreate(normalized, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || uri.UserInfo.Length > 0)
        {
            return false;
        }

        var sameHost = host.HasValue
            && string.Equals(uri.Authority, host.Value, StringComparison.OrdinalIgnoreCase);
        if (!sameHost)
        {
            return true;
        }

        var path = uri.AbsolutePath;
        if (pathBase.HasValue && path.StartsWith(pathBase.Value + "/", StringComparison.OrdinalIgnoreCase))
        {
            path = path[pathBase.Value!.Length..];
        }
        if (!path.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
        {
            return true;   // ảnh tĩnh khác trên cùng server: giữ nguyên link
        }

        normalized = path;
        return LocalPath.IsMatch(path);
    }

    /// <summary>Hai giá trị cùng chỉ một ảnh upload (dữ liệu cũ có thể lưu link đầy đủ thay vì path).</summary>
    public static bool IsSameImage(string? stored, string localPath) =>
        stored is not null
        && (stored == localPath || (IsLocal(localPath) && stored.EndsWith(localPath, StringComparison.Ordinal)));
}
