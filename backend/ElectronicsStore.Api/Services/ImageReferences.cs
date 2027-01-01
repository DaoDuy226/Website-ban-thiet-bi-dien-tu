using ElectronicsStore.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Services;

/// <summary>Kiểm tra một ảnh upload còn được bản ghi nào dùng không.</summary>
public interface IImageUsage
{
    Task<bool> IsUsedAsync(string path, CancellationToken ct);
}

public sealed class DbImageUsage(AppDbContext db) : IImageUsage
{
    // EndsWith để tính cả dữ liệu cũ lưu link đầy đủ (https://host/uploads/...). Tên file là GUID nên không khớp nhầm.
    public async Task<bool> IsUsedAsync(string path, CancellationToken ct) =>
        await db.ProductImages.AnyAsync(i => i.Url.EndsWith(path), ct)
        || await db.Products.AnyAsync(p => p.ThumbnailUrl != null && p.ThumbnailUrl.EndsWith(path), ct)
        || await db.ProductVariants.AnyAsync(v => v.ImageUrl != null && v.ImageUrl.EndsWith(path), ct)
        || await db.Brands.AnyAsync(b => b.LogoUrl != null && b.LogoUrl.EndsWith(path), ct)
        || await db.Banners.AnyAsync(b => b.ImageUrl.EndsWith(path), ct)
        // Đơn hàng giữ ảnh tại thời điểm mua, xóa file là hỏng lịch sử đơn
        || await db.OrderItems.AnyAsync(i => i.ImageUrl != null && i.ImageUrl.EndsWith(path), ct);
}

/// <summary>
/// Khóa chung cho "gán ảnh vào bản ghi" và "kiểm tra rồi xóa file", để file không bị xóa
/// đúng lúc một request khác vừa gán nó. Đủ dùng vì ảnh lưu trên đĩa của một server.
/// </summary>
public sealed class ImageReferenceGate
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public async Task<IDisposable> EnterAsync(CancellationToken ct)
    {
        await _semaphore.WaitAsync(ct);
        return new Releaser(_semaphore);
    }

    private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                semaphore.Release();
            }
        }
    }
}

public sealed record ImageUrlResult(string? Url, string? Error);

/// <summary>Kiểm tra URL ảnh trước khi lưu và dọn file ảnh cũ khi không còn bản ghi nào dùng.</summary>
public sealed class ImageReferences(
    IImageUsage usage,
    IImageStorage storage,
    ImageReferenceGate gate,
    ILogger<ImageReferences> logger)
{
    /// <summary>Thư mục ảnh của sản phẩm và biến thể.</summary>
    public static readonly IReadOnlyCollection<string> ProductFolders = ["products", "variants", "misc"];
    public static readonly IReadOnlyCollection<string> BrandFolders = ["brands", "misc"];
    public static readonly IReadOnlyCollection<string> BannerFolders = ["banners", "misc"];

    /// <summary>Giữ khóa từ lúc đọc bản ghi tới khi lưu DB và dọn ảnh xong.</summary>
    public Task<IDisposable> LockAsync(CancellationToken ct) => gate.EnterAsync(ct);

    /// <summary>
    /// Chuẩn hóa URL client gửi. Giá trị không đổi so với DB thì chấp nhận luôn,
    /// để dữ liệu cũ không chặn việc sửa các trường khác.
    /// </summary>
    public async Task<ImageUrlResult> ResolveAsync(
        string? value, string? current, HostString host, PathString pathBase, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return new ImageUrlResult(null, null);
        }
        if (value.Trim() == current)
        {
            return new ImageUrlResult(current, null);
        }
        if (!ImageUrlPolicy.TryNormalize(value, host, pathBase, out var normalized))
        {
            return new ImageUrlResult(null, ImageUrlPolicy.InvalidMessage);
        }
        if (ImageUrlPolicy.IsLocal(normalized)
            && !ImageUrlPolicy.IsSameImage(current, normalized)
            && !await storage.ExistsAsync(normalized, ct))
        {
            return new ImageUrlResult(null, "Ảnh không còn trên server. Hãy upload lại ảnh.");
        }
        return new ImageUrlResult(normalized, null);
    }

    /// <summary>
    /// Gọi SAU khi DB đã lưu, trong lúc còn giữ khóa. Chỉ xóa file nằm trong thư mục cho phép và không còn ai dùng.
    /// Lỗi khi dọn chỉ ghi log: dữ liệu đã lưu xong nên không được trả lỗi cho client.
    /// </summary>
    public async Task CleanupAsync(IEnumerable<string?> oldUrls, IReadOnlyCollection<string> folders)
    {
        foreach (var url in oldUrls.Where(u => ImageUrlPolicy.IsLocalIn(u, folders)).Distinct().ToList())
        {
            try
            {
                if (!await usage.IsUsedAsync(url!, CancellationToken.None))
                {
                    await storage.DeleteAsync(url, CancellationToken.None);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Không dọn được ảnh cũ {ImagePath}.", url);
            }
        }
    }
}
