namespace ElectronicsStore.Api.Services;

/// <summary>
/// Nơi lưu ảnh upload. Hiện lưu trong wwwroot/uploads của server (LocalImageStorage).
/// Nếu nhóm chuyển sang Cloudinary chỉ cần viết thêm một class cài interface này và đổi một dòng ở Program.cs.
/// </summary>
public interface IImageStorage
{
    /// <summary>Lưu file, trả về đường dẫn để lưu vào DB, ví dụ "/uploads/products/abc.jpg".</summary>
    Task<string> SaveAsync(IFormFile file, string folder, CancellationToken ct);

    /// <summary>Xóa file đã lưu. Link ngoài (https://...) thì bỏ qua.</summary>
    Task DeleteAsync(string? url, CancellationToken ct);

    /// <summary>File của đường dẫn "/uploads/..." có tồn tại không.</summary>
    Task<bool> ExistsAsync(string url, CancellationToken ct);
}

public sealed class LocalImageStorage(IWebHostEnvironment env) : IImageStorage
{
    private string UploadsRoot => Path.GetFullPath(Path.Combine(env.ContentRootPath, "wwwroot", "uploads"));

    public async Task<string> SaveAsync(IFormFile file, string folder, CancellationToken ct)
    {
        // Tên thư mục do code truyền vào, kiểm tra thêm để không bao giờ ghi ra ngoài uploads
        if (folder.Length == 0 || !folder.All(c => char.IsAsciiLetterLower(c) || c == '-'))
        {
            throw new ArgumentException("Tên thư mục ảnh không hợp lệ.", nameof(folder));
        }

        // Đuôi lấy theo nội dung thật của file (byte đầu), không theo tên file người dùng gửi
        var extension = await ImageUploadRules.DetectExtensionAsync(file, ct)
            ?? throw new InvalidOperationException("File ảnh chưa được kiểm tra trước khi lưu.");
        var directory = Path.Combine(UploadsRoot, folder);
        Directory.CreateDirectory(directory);

        // Tên file ngẫu nhiên: không trùng, không lộ tên gốc, không bị chèn đường dẫn lạ
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var savedPath = Path.Combine(directory, fileName);
        try
        {
            await using var stream = File.Create(savedPath);
            await file.CopyToAsync(stream, ct);
        }
        catch
        {
            // Người dùng hủy upload hoặc đầy ổ đĩa: xóa phần đã ghi dở. Xóa không được thì vẫn giữ lỗi gốc
            try { File.Delete(savedPath); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            throw;
        }

        return $"/uploads/{folder}/{fileName}";
    }

    public Task DeleteAsync(string? url, CancellationToken ct)
    {
        if (ResolvePath(url) is { } fullPath && File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(string url, CancellationToken ct) =>
        Task.FromResult(ResolvePath(url) is { } fullPath && File.Exists(fullPath));

    /// <summary>Đường dẫn thật trên đĩa, hoặc null nếu là link ngoài hay trỏ ra ngoài thư mục uploads.</summary>
    private string? ResolvePath(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("/uploads/", StringComparison.Ordinal))
        {
            return null;
        }

        var relative = url["/uploads/".Length..].Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(UploadsRoot, relative));
        return fullPath.StartsWith(UploadsRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? fullPath : null;
    }
}

/// <summary>Kiểm tra file ảnh: đuôi, dung lượng và vài byte đầu của file (chặn file giả đuôi .jpg).</summary>
public static class ImageUploadRules
{
    public const long MaxBytes = 5 * 1024 * 1024;   // 5 MB mỗi ảnh
    public const int MaxFilesPerRequest = 10;

    // Chữ ký đầy đủ của PNG là 8 byte
    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static readonly HashSet<string> AllowedExtensions =
        new([".jpg", ".jpeg", ".png", ".webp"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Đọc vài byte đầu để biết file thật sự là JPG, PNG hay WEBP.
    /// Trả về đuôi để lưu (".jpg", ".png", ".webp"), hoặc null nếu không phải ảnh hợp lệ.
    /// Nhờ vậy ảnh PNG bị đặt tên .jpg vẫn được lưu là .png và trình duyệt nhận đúng Content-Type.
    /// </summary>
    public static async Task<string?> DetectExtensionAsync(IFormFile file, CancellationToken ct)
    {
        var header = new byte[12];
        await using (var stream = file.OpenReadStream())
        {
            var read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
            if (read < header.Length)
            {
                return null;
            }
        }

        if (header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
        {
            return ".jpg";
        }

        if (header.AsSpan().StartsWith(PngSignature))
        {
            return ".png";
        }

        if (header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F'
            && header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P')
        {
            return ".webp";
        }

        return null;
    }

    /// <summary>Trả về câu báo lỗi tiếng Việt, hoặc null nếu file hợp lệ.</summary>
    public static async Task<string?> ValidateAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length == 0)
        {
            return $"File \"{file.FileName}\" rỗng.";
        }

        if (file.Length > MaxBytes)
        {
            return $"Ảnh \"{file.FileName}\" vượt quá 5 MB.";
        }

        if (!AllowedExtensions.Contains(Path.GetExtension(file.FileName)))
        {
            return $"\"{file.FileName}\" không phải ảnh JPG, PNG hoặc WEBP.";
        }

        return await DetectExtensionAsync(file, ct) is null
            ? $"\"{file.FileName}\" không phải file ảnh hợp lệ."
            : null;
    }
}