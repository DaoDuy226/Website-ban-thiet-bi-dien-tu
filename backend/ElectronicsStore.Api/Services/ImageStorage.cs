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
}

public sealed class LocalImageStorage(IWebHostEnvironment env) : IImageStorage
{
    private string UploadsRoot => Path.GetFullPath(Path.Combine(env.ContentRootPath, "wwwroot", "uploads"));

    public async Task<string> SaveAsync(IFormFile file, string folder, CancellationToken ct)
    {
        var extension = ImageUploadRules.GetExtension(file);
        var directory = Path.Combine(UploadsRoot, folder);
        Directory.CreateDirectory(directory);

        // Tên file ngẫu nhiên: không trùng, không lộ tên gốc, không bị chèn đường dẫn lạ
        var fileName = $"{Guid.NewGuid():N}{extension}";
        await using (var stream = File.Create(Path.Combine(directory, fileName)))
        {
            await file.CopyToAsync(stream, ct);
        }

        return $"/uploads/{folder}/{fileName}";
    }

    public Task DeleteAsync(string? url, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("/uploads/", StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        var relative = url["/uploads/".Length..].Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(UploadsRoot, relative));

        // Chỉ xóa file nằm trong thư mục uploads
        if (fullPath.StartsWith(UploadsRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal) && File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }
}

/// <summary>Kiểm tra file ảnh: đuôi, dung lượng và vài byte đầu của file (chặn file giả đuôi .jpg).</summary>
public static class ImageUploadRules
{
    public const long MaxBytes = 5 * 1024 * 1024;   // 5 MB mỗi ảnh
    public const int MaxFilesPerRequest = 10;

    private static readonly Dictionary<string, string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = ".jpg",
        [".jpeg"] = ".jpg",
        [".png"] = ".png",
        [".webp"] = ".webp"
    };

    public static string GetExtension(IFormFile file) =>
        Extensions.GetValueOrDefault(Path.GetExtension(file.FileName), ".jpg");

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

        if (!Extensions.ContainsKey(Path.GetExtension(file.FileName)))
        {
            return $"\"{file.FileName}\" không phải ảnh JPG, PNG hoặc WEBP.";
        }

        var header = new byte[12];
        await using (var stream = file.OpenReadStream())
        {
            var read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
            if (read < header.Length)
            {
                return $"\"{file.FileName}\" không phải file ảnh hợp lệ.";
            }
        }

        var isJpeg = header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        var isPng = header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
        var isWebp = header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F'
                     && header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P';

        return isJpeg || isPng || isWebp ? null : $"\"{file.FileName}\" không phải file ảnh hợp lệ.";
    }
}
