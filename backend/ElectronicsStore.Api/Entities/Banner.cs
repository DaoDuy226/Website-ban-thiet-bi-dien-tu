namespace ElectronicsStore.Api.Entities;

/// <summary>Banner trang chủ, do Admin hoặc Marketing quản lý.</summary>
public class Banner
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    /// <summary>Đường dẫn ảnh, ví dụ "/uploads/banners/abc.webp" hoặc link https://...</summary>
    public string ImageUrl { get; set; } = string.Empty;
    /// <summary>Bấm banner thì đi tới đâu, ví dụ "/products/iphone-16" hoặc https://...</summary>
    public string? LinkUrl { get; set; }
    /// <summary>Số nhỏ hiện trước.</summary>
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Bắt đầu hiện (UTC). Null là hiện ngay.</summary>
    public DateTime? StartsAt { get; set; }
    /// <summary>Hết hiện (UTC). Null là không hết hạn.</summary>
    public DateTime? EndsAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
