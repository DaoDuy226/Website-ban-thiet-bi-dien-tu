using System.ComponentModel.DataAnnotations;

namespace ElectronicsStore.Api.Dtos.Engagement;

/// <summary>Dữ liệu gửi lên khi viết hoặc sửa đánh giá.</summary>
public sealed class ReviewRequest
{
    [Range(1, 5, ErrorMessage = "Vui lòng chọn từ 1 đến 5 sao.")]
    public int Rating { get; set; }

    [StringLength(1000, ErrorMessage = "Nội dung đánh giá tối đa 1000 ký tự.")]
    public string? Comment { get; set; }
}

public sealed class ReviewListQuery
{
    [Range(1, int.MaxValue, ErrorMessage = "Trang phải từ 1 trở lên.")]
    public int Page { get; set; } = 1;

    [Range(1, 50, ErrorMessage = "Số đánh giá mỗi trang từ 1 đến 50.")]
    public int PageSize { get; set; } = 10;

    /// <summary>Lọc theo số sao (1–5). Bỏ trống = tất cả.</summary>
    [Range(1, 5, ErrorMessage = "Số sao từ 1 đến 5.")]
    public int? Rating { get; set; }
}

public record ReviewDto(
    int Id,
    int ProductId,
    int Rating,
    string? Comment,
    string UserName,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    // true nếu là đánh giá của người đang đăng nhập (để hiện nút Sửa / Xóa)
    bool IsMine);

/// <summary>Tóm tắt đánh giá: điểm trung bình, tổng số, số lượng theo từng mức sao ("1".."5").</summary>
public record ReviewSummaryDto(
    double Average,
    int Count,
    IReadOnlyDictionary<string, int> Distribution);

public record ReviewListResponse(
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    ReviewSummaryDto Summary,
    IReadOnlyList<ReviewDto> Items,
    // Người đang đăng nhập đã đánh giá chưa, được phép đánh giá không (đã mua và nhận hàng)
    bool CanReview,
    ReviewDto? MyReview);

public sealed class AddWishlistRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Sản phẩm không hợp lệ.")]
    public int ProductId { get; set; }
}

public record WishlistItemDto(
    int ProductId,
    string Name,
    string Slug,
    string? ThumbnailUrl,
    string BrandName,
    long MinPrice,
    int MaxDiscountPercent,
    bool InStock,
    double Rating,
    int ReviewCount,
    DateTime AddedAt);
