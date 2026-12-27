using System.ComponentModel.DataAnnotations;

namespace ElectronicsStore.Api.Dtos.Catalog;

/// <summary>Danh mục cho trang quản trị: có cả danh mục đang ẩn, đếm tất cả sản phẩm (kể cả đang ẩn).</summary>
public record AdminCategoryDto(
    int Id,
    string Name,
    string Slug,
    int? ParentId,
    string? ParentName,
    bool IsActive,
    int ProductCount,
    int ChildCount);

/// <summary>Body thêm / sửa danh mục.</summary>
public sealed class AdminCategoryRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên danh mục.")]
    [StringLength(100, ErrorMessage = "Tên danh mục tối đa 100 ký tự.")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Bỏ trống thì tự tạo từ tên, ví dụ "Điện thoại" → "dien-thoai".</summary>
    [StringLength(120, ErrorMessage = "Slug tối đa 120 ký tự.")]
    public string? Slug { get; set; }

    /// <summary>Id danh mục cha, null nếu là danh mục gốc.</summary>
    public int? ParentId { get; set; }

    /// <summary>false = ẩn khỏi menu và trang khách.</summary>
    public bool IsActive { get; set; } = true;
}

/// <summary>Thương hiệu cho trang quản trị, đếm tất cả sản phẩm (kể cả đang ẩn).</summary>
public record AdminBrandDto(
    int Id,
    string Name,
    string Slug,
    string? LogoUrl,
    int ProductCount);

/// <summary>Body thêm / sửa thương hiệu.</summary>
public sealed class AdminBrandRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên thương hiệu.")]
    [StringLength(100, ErrorMessage = "Tên thương hiệu tối đa 100 ký tự.")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Bỏ trống thì tự tạo từ tên.</summary>
    [StringLength(120, ErrorMessage = "Slug tối đa 120 ký tự.")]
    public string? Slug { get; set; }

    /// <summary>Đường dẫn logo, lấy từ API POST /api/admin/uploads/images (folder "brands") hoặc link ngoài.</summary>
    [StringLength(500, ErrorMessage = "Đường dẫn logo tối đa 500 ký tự.")]
    public string? LogoUrl { get; set; }
}
