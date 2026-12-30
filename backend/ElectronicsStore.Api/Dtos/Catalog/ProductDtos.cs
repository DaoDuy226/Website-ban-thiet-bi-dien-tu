using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace ElectronicsStore.Api.Dtos.Catalog;

/// <summary>
/// Tham số của GET /api/products. Tên khớp với URL của trang danh mục React (catalogService.js).
/// Danh sách nhiều giá trị gửi dạng chuỗi cách nhau dấu phẩy, ví dụ brands=apple,samsung.
/// </summary>
public sealed class ProductQuery
{
    /// <summary>Từ khóa tìm kiếm (không phân biệt dấu, hoa thường).</summary>
    public string? Q { get; set; }

    /// <summary>Slug danh mục, "all" hoặc bỏ trống = tất cả.</summary>
    public string? Category { get; set; }

    /// <summary>Slug thương hiệu, cách nhau dấu phẩy.</summary>
    public string? Brands { get; set; }

    [Range(0, long.MaxValue, ErrorMessage = "Giá tối thiểu không hợp lệ.")]
    public long? MinPrice { get; set; }

    [Range(0, long.MaxValue, ErrorMessage = "Giá tối đa không hợp lệ.")]
    public long? MaxPrice { get; set; }

    /// <summary>Ví dụ ram=8 GB,16 GB</summary>
    public string? Ram { get; set; }

    /// <summary>Ví dụ storage=256 GB,512 GB (so với Storage của biến thể)</summary>
    public string? Storage { get; set; }

    /// <summary>Ví dụ refreshRate=120 Hz</summary>
    public string? RefreshRate { get; set; }

    /// <summary>Ví dụ connectivity=5G,Wi-Fi 7</summary>
    public string? Connectivity { get; set; }

    /// <summary>"1" hoặc "true" = chỉ lấy hàng còn trong kho.</summary>
    public string? InStock { get; set; }

    /// <summary>featured | price-asc | price-desc | newest | rating-desc | discount-desc</summary>
    public string? Sort { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Trang phải từ 1 trở lên.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "Số sản phẩm mỗi trang từ 1 đến 100.")]
    public int PageSize { get; set; } = 9;
}

public record ProductVariantDto(
    int Id,
    string Name,
    string Sku,
    string? Color,
    string? Storage,
    long Price,
    long? OriginalPrice,
    int StockQuantity,
    string? ImageUrl,
    // Giá flash sale đang chạy của biến thể, null nếu không có
    VariantFlashSaleDto? FlashSale = null,
    // Mã Hex gần đúng của Color, ví dụ "#1F2020"; null nếu không có màu hoặc không nhận ra tên màu
    string? ColorHex = null);

/// <summary>Flash sale đang áp dụng cho một biến thể.</summary>
public record VariantFlashSaleDto(
    int FlashSaleId,
    long SalePrice,
    int DiscountPercent,
    // Số suất còn mua được = min(suất còn lại, tồn kho)
    int Remaining,
    DateTime EndsAt);

public record ProductImageDto(
    int Id,
    string Url,
    int SortOrder);

/// <summary>Một thẻ sản phẩm trên trang danh mục.</summary>
public record ProductListItemDto(
    int Id,
    string Name,
    string Slug,
    string CategorySlug,
    string CategoryName,
    string BrandSlug,
    string BrandName,
    string? ShortDescription,
    string? ThumbnailUrl,
    // Giá thấp nhất trong các biến thể khớp bộ lọc.
    long MinPrice,
    // % giảm lớn nhất trong các biến thể khớp bộ lọc.
    int MaxDiscountPercent,
    bool InStock,
    double Rating,
    int ReviewCount,
    int SoldCount,
    DateTime CreatedAt,
    IReadOnlyDictionary<string, JsonElement> Specifications,
    // Chỉ các biến thể khớp bộ lọc giá, bộ nhớ, còn hàng.
    IReadOnlyList<ProductVariantDto> Variants,
    // Biến thể nên chọn sẵn: còn hàng và khớp bộ lọc.
    ProductVariantDto? DefaultVariant,
    // Giá flash sale thấp nhất trong các biến thể đang có flash sale, null nếu không có
    long? FlashSalePrice = null,
    // Giờ kết thúc sớm nhất của các flash sale đó (UTC), để hiện đồng hồ đếm ngược
    DateTime? FlashSaleEndsAt = null);

/// <summary>Số sản phẩm theo từng danh mục / thương hiệu (để hiện cạnh ô tích trong bộ lọc).</summary>
public record CatalogFacetsDto(
    IReadOnlyDictionary<string, int> Categories,
    IReadOnlyDictionary<string, int> Brands);

public record ProductListResponse(
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    IReadOnlyList<ProductListItemDto> Items,
    CatalogFacetsDto Facets);

/// <summary>Trang chi tiết sản phẩm.</summary>
public record ProductDetailDto(
    int Id,
    string Name,
    string Slug,
    int CategoryId,
    string CategorySlug,
    string CategoryName,
    int BrandId,
    string BrandSlug,
    string BrandName,
    string? ShortDescription,
    string? Description,
    string? ThumbnailUrl,
    long MinPrice,
    long MaxPrice,
    bool InStock,
    double Rating,
    int ReviewCount,
    int SoldCount,
    DateTime CreatedAt,
    IReadOnlyDictionary<string, JsonElement> Specifications,
    IReadOnlyList<ProductImageDto> Images,
    IReadOnlyList<ProductVariantDto> Variants,
    ProductVariantDto? DefaultVariant,
    // Giá flash sale thấp nhất trong các biến thể đang có flash sale, null nếu không có
    long? FlashSalePrice = null,
    // Giờ kết thúc sớm nhất của các flash sale đó (UTC), để hiện đồng hồ đếm ngược
    DateTime? FlashSaleEndsAt = null,
    // Số đo thật, null nếu sản phẩm chưa có đủ số đo
    ProductDimensionsDto? Dimensions = null);
