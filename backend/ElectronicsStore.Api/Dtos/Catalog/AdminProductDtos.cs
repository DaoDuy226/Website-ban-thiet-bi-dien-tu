using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace ElectronicsStore.Api.Dtos.Catalog;

public sealed class AdminProductQuery
{
    public string? Q { get; set; }
    public int? CategoryId { get; set; }
    public int? BrandId { get; set; }
    public bool? IsActive { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Trang phải từ 1 trở lên.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "Số sản phẩm mỗi trang từ 1 đến 100.")]
    public int PageSize { get; set; } = 20;
}

public sealed class AdminVariantUpsertRequest
{
    /// <summary>Null hoặc 0 khi tạo biến thể mới; > 0 khi cập nhật biến thể đã có.</summary>
    public int? Id { get; set; }

    [Required(ErrorMessage = "Tên biến thể không được để trống.")]
    [StringLength(150, ErrorMessage = "Tên biến thể tối đa 150 ký tự.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mã SKU không được để trống.")]
    [StringLength(64, ErrorMessage = "Mã SKU tối đa 64 ký tự.")]
    public string Sku { get; set; } = string.Empty;

    [StringLength(50, ErrorMessage = "Màu sắc tối đa 50 ký tự.")]
    public string? Color { get; set; }

    [StringLength(50, ErrorMessage = "Dung lượng tối đa 50 ký tự.")]
    public string? Storage { get; set; }

    [Range(0, long.MaxValue, ErrorMessage = "Giá bán phải lớn hơn hoặc bằng 0.")]
    public long Price { get; set; }

    [Range(0, long.MaxValue, ErrorMessage = "Giá gốc phải lớn hơn hoặc bằng 0.")]
    public long? OriginalPrice { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Tồn kho phải lớn hơn hoặc bằng 0.")]
    public int StockQuantity { get; set; }

    [StringLength(500, ErrorMessage = "Đường dẫn ảnh biến thể tối đa 500 ký tự.")]
    public string? ImageUrl { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed class AdminProductUpsertRequest
{
    [Required(ErrorMessage = "Tên sản phẩm không được để trống.")]
    [StringLength(200, ErrorMessage = "Tên sản phẩm tối đa 200 ký tự.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(220, ErrorMessage = "Slug tối đa 220 ký tự.")]
    public string? Slug { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn danh mục hợp lệ.")]
    public int CategoryId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn thương hiệu hợp lệ.")]
    public int BrandId { get; set; }

    [StringLength(500, ErrorMessage = "Mô tả ngắn tối đa 500 ký tự.")]
    public string? ShortDescription { get; set; }

    public string? Description { get; set; }

    /// <summary>Chuỗi JSON thông số kỹ thuật, ví dụ {"RAM":"8 GB","Chip":"Apple A18"}.</summary>
    public string? Specifications { get; set; }

    [StringLength(500, ErrorMessage = "Ảnh đại diện tối đa 500 ký tự.")]
    public string? ThumbnailUrl { get; set; }

    public bool IsActive { get; set; } = true;

    [Required(ErrorMessage = "Sản phẩm cần ít nhất một biến thể.")]
    [MinLength(1, ErrorMessage = "Sản phẩm cần ít nhất một biến thể.")]
    public List<AdminVariantUpsertRequest> Variants { get; set; } = [];
}

public sealed class AdminProductStatusRequest
{
    public bool IsActive { get; set; }
}

public record AdminVariantDto(
    int Id,
    string Name,
    string Sku,
    string? Color,
    string? Storage,
    long Price,
    long? OriginalPrice,
    int StockQuantity,
    string? ImageUrl,
    bool IsActive);

public record AdminProductDto(
    int Id,
    string Name,
    string Slug,
    int CategoryId,
    string CategoryName,
    int BrandId,
    string BrandName,
    string? ShortDescription,
    string? Description,
    IReadOnlyDictionary<string, JsonElement> Specifications,
    string? ThumbnailUrl,
    bool IsActive,
    bool HasOrders,
    int TotalStock,
    long MinPrice,
    long MaxPrice,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<AdminVariantDto> Variants);

public record AdminProductListResponse(
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    IReadOnlyList<AdminProductDto> Items);

public record AdminDeleteProductResult(
    int Id,
    bool Deleted,
    bool SoftHidden,
    string Message);
