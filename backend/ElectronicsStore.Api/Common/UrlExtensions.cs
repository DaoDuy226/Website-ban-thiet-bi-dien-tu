namespace ElectronicsStore.Api.Common;

public static class UrlExtensions
{
    /// <summary>
    /// Ảnh upload lên server được lưu dạng đường dẫn tương đối "/uploads/...".
    /// Hàm này đổi thành link đầy đủ "https://host/uploads/..." để React (chạy ở origin khác) hiển thị được.
    /// Link ngoài (https://...) và null giữ nguyên.
    /// </summary>
    public static string? ToAbsoluteUrl(this HttpRequest request, string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        return url.StartsWith('/')
            ? $"{request.Scheme}://{request.Host}{request.PathBase}{url}"
            : url;
    }
}
