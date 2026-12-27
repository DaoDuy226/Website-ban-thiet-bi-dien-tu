namespace ElectronicsStore.Api.Entities;

/// <summary>Sản phẩm chung, ví dụ "iPhone 16". Giá và tồn kho nằm ở từng biến thể (ProductVariant).</summary>
public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? ShortDescription { get; set; }
    public string? Description { get; set; }
    /// <summary>Thông số kỹ thuật dạng JSON, ví dụ {"Màn hình":"6.1 inch","Chip":"A18"}.</summary>
    public string? Specifications { get; set; }
    public string? ThumbnailUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public int BrandId { get; set; }
    public Brand Brand { get; set; } = null!;

    public ICollection<ProductVariant> Variants { get; set; } = [];
    public ICollection<ProductImage> Images { get; set; } = [];
}
