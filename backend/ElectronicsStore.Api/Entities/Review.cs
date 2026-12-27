namespace ElectronicsStore.Api.Entities;

/// <summary>Đánh giá sản phẩm. Mỗi tài khoản đánh giá một sản phẩm một lần (sửa lại được).</summary>
public class Review
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string UserId { get; set; } = string.Empty;
    /// <summary>Số sao từ 1 đến 5.</summary>
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public Product Product { get; set; } = null!;
    public AppUser User { get; set; } = null!;
}
