namespace ElectronicsStore.Api.Dtos.Catalog;

/// <summary>Danh mục trả về cho front-end. ProductCount = số sản phẩm đang bán.</summary>
public record CategoryDto(
    int Id,
    string Name,
    string Slug,
    int? ParentId,
    int ProductCount);

/// <summary>Thương hiệu trả về cho front-end. ProductCount = số sản phẩm đang bán (theo danh mục nếu có lọc).</summary>
public record BrandDto(
    int Id,
    string Name,
    string Slug,
    string? LogoUrl,
    int ProductCount);
