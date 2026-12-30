using System.ComponentModel.DataAnnotations;
using ElectronicsStore.Api.Common;

namespace ElectronicsStore.Api.Dtos.Marketing;

// ===== Dữ liệu gửi lên =====

/// <summary>Một biến thể đưa vào flash sale.</summary>
public sealed class FlashSaleItemInput
{
    [Range(1, int.MaxValue, ErrorMessage = "Biến thể không hợp lệ.")]
    public int VariantId { get; set; }

    [Range(1, PriceLimits.Max, ErrorMessage = "Giá sale phải lớn hơn 0 và không quá 100 tỷ đồng.")]
    public long SalePrice { get; set; }

    [Range(1, 100000, ErrorMessage = "Số suất từ 1 đến 100000.")]
    public int Quantity { get; set; }
}

/// <summary>
/// Tạo đợt flash sale. Thời gian gửi dạng ISO có múi giờ, ví dụ "2026-12-24T20:00:00+07:00",
/// server tự đổi sang UTC.
/// </summary>
public sealed class CreateFlashSaleRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên đợt flash sale.")]
    [StringLength(200, ErrorMessage = "Tên tối đa 200 ký tự.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn thời gian bắt đầu.")]
    public DateTimeOffset? StartsAt { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn thời gian kết thúc.")]
    public DateTimeOffset? EndsAt { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>Có thể để trống rồi thêm biến thể sau bằng POST /items.</summary>
    [Required(ErrorMessage = "Danh sách biến thể không hợp lệ.")]
    [NoNullItems(ErrorMessage = "Danh sách biến thể có dòng bị trống.")]
    public List<FlashSaleItemInput> Items { get; set; } = [];
}

/// <summary>Sửa tên, thời gian, trạng thái của đợt (không đụng tới danh sách biến thể).</summary>
public sealed class UpdateFlashSaleRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên đợt flash sale.")]
    [StringLength(200, ErrorMessage = "Tên tối đa 200 ký tự.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn thời gian bắt đầu.")]
    public DateTimeOffset? StartsAt { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn thời gian kết thúc.")]
    public DateTimeOffset? EndsAt { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed class SetFlashSaleActiveRequest
{
    [Required(ErrorMessage = "Thiếu trạng thái bật/tắt.")]
    public bool? IsActive { get; set; }
}

/// <summary>Thêm biến thể vào đợt. Biến thể đã có trong đợt thì cập nhật giá sale và số suất.</summary>
public sealed class UpsertFlashSaleItemsRequest
{
    [Required(ErrorMessage = "Vui lòng chọn ít nhất một biến thể.")]
    [MinLength(1, ErrorMessage = "Vui lòng chọn ít nhất một biến thể.")]
    [NoNullItems(ErrorMessage = "Danh sách biến thể có dòng bị trống.")]
    public List<FlashSaleItemInput> Items { get; set; } = [];
}

public sealed class UpdateFlashSaleItemRequest
{
    [Range(1, PriceLimits.Max, ErrorMessage = "Giá sale phải lớn hơn 0 và không quá 100 tỷ đồng.")]
    public long SalePrice { get; set; }

    [Range(1, 100000, ErrorMessage = "Số suất từ 1 đến 100000.")]
    public int Quantity { get; set; }
}

public sealed class FlashSaleListQuery
{
    /// <summary>all | running | upcoming | ended | inactive</summary>
    public string? Status { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Trang phải từ 1 trở lên.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "Số dòng mỗi trang từ 1 đến 100.")]
    public int PageSize { get; set; } = 20;
}

// ===== Dữ liệu trả về =====

/// <summary>
/// Status: "running" đang chạy · "upcoming" sắp diễn ra · "ended" đã kết thúc · "inactive" đã tắt (chưa kết thúc)
/// </summary>
public record FlashSaleSummaryDto(
    int Id,
    string Name,
    DateTime StartsAt,
    DateTime EndsAt,
    bool IsActive,
    string Status,
    int ItemCount,
    int TotalQuantity,
    int TotalSold);

public record FlashSaleListResponse(
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    IReadOnlyList<FlashSaleSummaryDto> Items);

public record FlashSaleItemDto(
    int Id,
    int ProductId,
    string ProductName,
    string ProductSlug,
    string? ImageUrl,
    int VariantId,
    string VariantName,
    string Sku,
    // Giá bán hiện tại của biến thể (giá gốc để so)
    long OriginalPrice,
    long SalePrice,
    int DiscountPercent,
    int Quantity,
    int SoldCount,
    // Số suất còn mua được = min(Quantity - SoldCount, tồn kho)
    int Remaining,
    int StockQuantity);

public record FlashSaleDetailDto(
    int Id,
    string Name,
    DateTime StartsAt,
    DateTime EndsAt,
    bool IsActive,
    string Status,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<FlashSaleItemDto> Items);

/// <summary>Đợt flash sale cho trang chủ.</summary>
public record PublicFlashSaleDto(
    int Id,
    string Name,
    DateTime StartsAt,
    DateTime EndsAt,
    IReadOnlyList<FlashSaleItemDto> Items);

/// <summary>
/// ServerTime: giờ server (UTC) để front-end đếm ngược đúng kể cả khi đồng hồ máy người dùng lệch.
/// Running: các đợt đang chạy. Upcoming: tối đa 3 đợt sắp tới.
/// </summary>
public record ActiveFlashSalesResponse(
    DateTime ServerTime,
    IReadOnlyList<PublicFlashSaleDto> Running,
    IReadOnlyList<PublicFlashSaleDto> Upcoming);
