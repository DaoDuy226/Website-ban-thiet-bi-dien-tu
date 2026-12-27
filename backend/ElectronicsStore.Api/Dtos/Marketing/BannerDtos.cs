using System.ComponentModel.DataAnnotations;

namespace ElectronicsStore.Api.Dtos.Marketing;

/// <summary>Banner cho trang chủ (GET /api/banners). ImageUrl là link đầy đủ.</summary>
public record BannerDto(
    int Id,
    string Title,
    string? Subtitle,
    string ImageUrl,
    string? LinkUrl,
    int SortOrder);

/// <summary>Banner trong trang quản trị. ImagePath là giá trị lưu DB (gửi lại khi sửa), ImageUrl để xem ảnh.</summary>
public record AdminBannerDto(
    int Id,
    string Title,
    string? Subtitle,
    string ImagePath,
    string ImageUrl,
    string? LinkUrl,
    int SortOrder,
    bool IsActive,
    DateTime? StartsAt,
    DateTime? EndsAt,
    /// <summary>scheduled (chưa tới giờ), running (đang hiện), expired (đã hết hạn), hidden (đang tắt)</summary>
    string Status,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

/// <summary>Dữ liệu tạo/sửa banner. Thời gian gửi dạng ISO có múi giờ, ví dụ "2026-12-24T00:00:00+07:00".</summary>
public sealed class AdminBannerRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tiêu đề banner.")]
    [StringLength(150, ErrorMessage = "Tiêu đề tối đa 150 ký tự.")]
    public string Title { get; set; } = string.Empty;

    [StringLength(300, ErrorMessage = "Mô tả phụ tối đa 300 ký tự.")]
    public string? Subtitle { get; set; }

    /// <summary>"path" lấy từ POST /api/admin/banners/image, hoặc link ảnh https://...</summary>
    [Required(ErrorMessage = "Vui lòng chọn ảnh banner.")]
    [StringLength(500, ErrorMessage = "Đường dẫn ảnh tối đa 500 ký tự.")]
    public string ImageUrl { get; set; } = string.Empty;

    /// <summary>Đường dẫn trong web (bắt đầu bằng "/") hoặc link http(s)://. Bỏ trống nếu banner không bấm được.</summary>
    [StringLength(500, ErrorMessage = "Link tối đa 500 ký tự.")]
    public string? LinkUrl { get; set; }

    /// <summary>Bỏ trống khi tạo mới thì banner xếp cuối.</summary>
    [Range(0, 10000, ErrorMessage = "Thứ tự từ 0 đến 10000.")]
    public int? SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset? StartsAt { get; set; }

    public DateTimeOffset? EndsAt { get; set; }
}

public sealed class SetBannerActiveRequest
{
    [Required(ErrorMessage = "Vui lòng gửi isActive.")]
    public bool? IsActive { get; set; }
}

/// <summary>Thứ tự mới: danh sách id của TẤT CẢ banner, banner đầu tiên hiện trước.</summary>
public sealed class ReorderBannersRequest
{
    [Required(ErrorMessage = "Vui lòng gửi danh sách id banner.")]
    public List<int> Ids { get; set; } = [];
}
