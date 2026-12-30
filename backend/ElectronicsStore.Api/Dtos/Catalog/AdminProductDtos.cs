using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using ElectronicsStore.Api.Common;

namespace ElectronicsStore.Api.Dtos.Catalog;

/// <summary>Tham số của GET /api/admin/products. Ví dụ ?q=iphone&amp;categoryId=1&amp;isActive=true&amp;page=1&amp;pageSize=20</summary>
public sealed class AdminProductQuery
{
    /// <summary>Tìm theo tên, slug hoặc mã SKU của biến thể.</summary>
    public string? Q { get; set; }
    public int? CategoryId { get; set; }
    public int? BrandId { get; set; }
    /// <summary>true = đang bán, false = đang ẩn, bỏ trống = tất cả.</summary>
    public bool? IsActive { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Trang phải từ 1 trở lên.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "Số sản phẩm mỗi trang từ 1 đến 100.")]
    public int PageSize { get; set; } = 20;
}

/// <summary>Body thêm / sửa một biến thể (màu, dung lượng, giá, tồn kho).</summary>
public sealed class AdminVariantRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên biến thể.")]
    [StringLength(150, ErrorMessage = "Tên biến thể tối đa 150 ký tự.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mã SKU.")]
    [StringLength(64, ErrorMessage = "Mã SKU tối đa 64 ký tự.")]
    public string Sku { get; set; } = string.Empty;

    [StringLength(50, ErrorMessage = "Màu tối đa 50 ký tự.")]
    public string? Color { get; set; }

    [StringLength(50, ErrorMessage = "Dung lượng tối đa 50 ký tự.")]
    public string? Storage { get; set; }

    [Range(0, PriceLimits.Max, ErrorMessage = "Giá bán từ 0 đến 100 tỷ đồng.")]
    public long Price { get; set; }

    /// <summary>Giá gốc trước giảm (để hiện gạch ngang), phải lớn hơn hoặc bằng giá bán.</summary>
    [Range(0, PriceLimits.Max, ErrorMessage = "Giá gốc từ 0 đến 100 tỷ đồng.")]
    public long? OriginalPrice { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Tồn kho không được âm.")]
    public int StockQuantity { get; set; }

    /// <summary>Lấy "path" từ POST /api/admin/uploads/images?folder=variants.</summary>
    [StringLength(500, ErrorMessage = "Đường dẫn ảnh tối đa 500 ký tự.")]
    public string? ImageUrl { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>Thông tin chung của sản phẩm (dùng cho cả thêm và sửa).</summary>
public class AdminProductRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên sản phẩm.")]
    [StringLength(200, ErrorMessage = "Tên sản phẩm tối đa 200 ký tự.")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Bỏ trống thì tự tạo từ tên.</summary>
    [StringLength(220, ErrorMessage = "Slug tối đa 220 ký tự.")]
    public string? Slug { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn danh mục.")]
    public int CategoryId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn thương hiệu.")]
    public int BrandId { get; set; }

    [StringLength(500, ErrorMessage = "Mô tả ngắn tối đa 500 ký tự.")]
    public string? ShortDescription { get; set; }

    public string? Description { get; set; }

    /// <summary>Thông số kỹ thuật dạng object, ví dụ { "RAM": "8 GB", "Chip": "Apple A18" }.</summary>
    public Dictionary<string, JsonElement>? Specifications { get; set; }

    private ProductDimensionsRequest? _dimensions;

    /// <summary>
    /// Số đo thật. Khi sửa: không gửi trường này thì giữ số đo cũ, gửi null thì xóa số đo.
    /// Số đo đặt trong specifications sẽ bị bỏ qua.
    /// </summary>
    public ProductDimensionsRequest? Dimensions
    {
        get => _dimensions;
        set
        {
            _dimensions = value;
            DimensionsSent = true;
        }
    }

    /// <summary>Phân biệt "không gửi" với "gửi null".</summary>
    internal bool DimensionsSent { get; private set; }

    [StringLength(500, ErrorMessage = "Đường dẫn ảnh đại diện tối đa 500 ký tự.")]
    public string? ThumbnailUrl { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>Body thêm sản phẩm: thông tin chung + ít nhất một biến thể.</summary>
public sealed class AdminCreateProductRequest : AdminProductRequest
{
    [Required(ErrorMessage = "Sản phẩm cần ít nhất một biến thể.")]
    [MinLength(1, ErrorMessage = "Sản phẩm cần ít nhất một biến thể.")]
    [NoNullItems(ErrorMessage = "Danh sách biến thể có dòng bị trống.")]
    public List<AdminVariantRequest> Variants { get; set; } = [];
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
    bool IsActive,
    bool HasOrders);

/// <summary>Một dòng trong bảng sản phẩm admin.</summary>
public record AdminProductListItemDto(
    int Id,
    string Name,
    string Slug,
    int CategoryId,
    string CategoryName,
    int BrandId,
    string BrandName,
    string? ThumbnailUrl,
    bool IsActive,
    int VariantCount,
    int TotalStock,
    long MinPrice,
    long MaxPrice,
    DateTime CreatedAt);

public record AdminProductListResponse(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<AdminProductListItemDto> Items);

/// <summary>Chi tiết sản phẩm cho form sửa.</summary>
public record AdminProductDetailDto(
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
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<AdminVariantDto> Variants,
    IReadOnlyList<ProductImageDto> Images,
    ProductDimensionsDto? Dimensions);
