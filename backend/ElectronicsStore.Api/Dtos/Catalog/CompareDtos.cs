using System.Text.Json;

namespace ElectronicsStore.Api.Dtos.Catalog;

/// <summary>Một cột (một sản phẩm) trong bảng so sánh.</summary>
public record CompareProductDto(
    int Id,
    string Name,
    string Slug,
    string? ThumbnailUrl,
    string CategorySlug,
    string CategoryName,
    string BrandName,
    long MinPrice,
    long MaxPrice,
    bool InStock,
    double Rating,
    int ReviewCount,
    IReadOnlyDictionary<string, JsonElement> Specifications,
    IReadOnlyList<ProductVariantDto> Variants,
    // Gallery theo SortOrder
    IReadOnlyList<ProductImageDto> Images,
    // Số đo thật, null nếu sản phẩm chưa có đủ số đo
    ProductDimensionsDto? Dimensions);

/// <summary>
/// Một dòng trong bảng so sánh. Key là key chuẩn (screen, ram... hoặc brand, priceFrom...), Label là nhãn tiếng Việt.
/// Values xếp đúng thứ tự cột của Products (null nếu sản phẩm không có thông số đó).
/// IsDifferent = true để front-end tô nổi dòng khác nhau.
/// </summary>
public record CompareRowDto(
    string Key,
    string Label,
    IReadOnlyList<string?> Values,
    bool IsDifferent);

public record CompareResponse(
    // Các sản phẩm theo đúng thứ tự ids gửi lên
    IReadOnlyList<CompareProductDto> Products,
    IReadOnlyList<CompareRowDto> Rows,
    // false nếu so sánh khác danh mục (ví dụ điện thoại với laptop): front-end có thể hiện cảnh báo
    bool SameCategory);
