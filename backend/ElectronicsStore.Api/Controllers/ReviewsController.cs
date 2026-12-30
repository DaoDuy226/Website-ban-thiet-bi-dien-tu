using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Engagement;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>
/// Đánh giá sản phẩm. Xem: ai cũng được. Viết / sửa: khách hàng đã đăng nhập.
/// Mặc định chỉ khách đã nhận hàng (có đơn Delivered chứa sản phẩm) mới được viết.
/// Muốn tắt điều kiện này khi demo: thêm "Reviews": { "RequireDeliveredOrder": false } vào appsettings.
/// </summary>
[ApiController]
[Route("api")]
[Produces("application/json")]
public sealed class ReviewsController(AppDbContext db, IConfiguration config) : ControllerBase
{
    private bool RequireDeliveredOrder => config.GetValue("Reviews:RequireDeliveredOrder", true);

    /// <summary>Danh sách đánh giá của sản phẩm (mới nhất trước) kèm điểm trung bình và số lượng theo sao.</summary>
    [HttpGet("products/{productId:int}/reviews")]
    [AllowAnonymous]
    [ProducesResponseType<ReviewListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReviewListResponse>> GetForProduct(
        int productId, [FromQuery] ReviewListQuery query, CancellationToken ct)
    {
        if (!await db.Products.VisibleToCustomers().AnyAsync(p => p.Id == productId, ct))
        {
            return ProductNotFound();
        }

        // Tóm tắt trên toàn bộ đánh giá (không phụ thuộc bộ lọc số sao)
        var counts = await db.Reviews
            .AsNoTracking()
            .Where(r => r.ProductId == productId)
            .GroupBy(r => r.Rating)
            .Select(g => new { Rating = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var total = counts.Sum(c => c.Count);
        var average = total == 0 ? 0 : Math.Round(counts.Sum(c => c.Rating * c.Count) / (double)total, 1);
        var distribution = Enumerable.Range(1, 5)
            .ToDictionary(i => i.ToString(), i => counts.FirstOrDefault(c => c.Rating == i)?.Count ?? 0);

        // Danh sách theo trang
        var userId = User.GetUserId();
        var filtered = db.Reviews.AsNoTracking().Where(r => r.ProductId == productId);
        if (query.Rating is int rating)
        {
            filtered = filtered.Where(r => r.Rating == rating);
        }

        var totalCount = await filtered.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)query.PageSize));
        var page = Math.Min(query.Page, totalPages);

        var items = await filtered
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Skip((page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(r => new ReviewDto(r.Id, r.ProductId, r.Rating, r.Comment, r.User.FullName,
                r.CreatedAt, r.UpdatedAt, userId != null && r.UserId == userId))
            .ToListAsync(ct);

        // Đánh giá của chính mình và quyền viết đánh giá
        ReviewDto? myReview = null;
        var canReview = false;
        if (userId is not null && User.IsInRole(AppRoles.Customer))
        {
            myReview = await db.Reviews
                .AsNoTracking()
                .Where(r => r.ProductId == productId && r.UserId == userId)
                .Select(r => new ReviewDto(r.Id, r.ProductId, r.Rating, r.Comment, r.User.FullName,
                    r.CreatedAt, r.UpdatedAt, true))
                .FirstOrDefaultAsync(ct);
            canReview = myReview is null && (!RequireDeliveredOrder || await HasDeliveredOrderAsync(userId, productId, ct));
        }

        return Ok(new ReviewListResponse(
            page,
            query.PageSize,
            totalCount,
            totalPages,
            new ReviewSummaryDto(average, total, distribution),
            items.Select(WithDisplayName).ToList(),
            canReview,
            myReview is null ? null : WithDisplayName(myReview)));
    }

    /// <summary>Viết đánh giá cho sản phẩm (mỗi tài khoản một lần).</summary>
    [HttpPost("products/{productId:int}/reviews")]
    [Authorize(Roles = AppRoles.Customer)]
    [ProducesResponseType<ReviewDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(int productId, ReviewRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId()!;

        if (!await db.Products.VisibleToCustomers().AnyAsync(p => p.Id == productId, ct))
        {
            return ProductNotFound();
        }

        if (await db.Reviews.AnyAsync(r => r.ProductId == productId && r.UserId == userId, ct))
        {
            return ReviewExists();
        }

        if (RequireDeliveredOrder && !await HasDeliveredOrderAsync(userId, productId, ct))
        {
            return ApiProblem.Create(StatusCodes.Status403Forbidden, "PURCHASE_REQUIRED",
                "Bạn cần mua và nhận sản phẩm này trước khi đánh giá.");
        }

        var review = new Review
        {
            ProductId = productId,
            UserId = userId,
            Rating = request.Rating,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim()
        };
        db.Reviews.Add(review);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.Violates(ex, DbErrors.ReviewProduct))
        {
            return ProductNotFound();   // sản phẩm vừa bị xóa
        }
        catch (DbUpdateException ex) when (DbErrors.Violates(ex, DbErrors.ReviewUnique))
        {
            // Hai request gửi cùng lúc: request sau vướng chỉ mục duy nhất (ProductId, UserId)
            return ReviewExists();
        }

        return await LoadDtoAsync(review.Id, userId, ct) is { } dto
            ? StatusCode(StatusCodes.Status201Created, dto)
            : ReviewNotFound();
    }

    /// <summary>Sửa đánh giá của chính mình.</summary>
    [HttpPut("reviews/{reviewId:int}")]
    [Authorize(Roles = AppRoles.Customer)]
    [ProducesResponseType<ReviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int reviewId, ReviewRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId()!;
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.Id == reviewId && r.UserId == userId, ct);
        if (review is null)
        {
            return ReviewNotFound();
        }

        review.Rating = request.Rating;
        review.Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim();
        review.UpdatedAt = DateTime.UtcNow;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ReviewNotFound();   // vừa bị xóa ở tab khác hoặc bởi Admin
        }

        return await LoadDtoAsync(review.Id, userId, ct) is { } dto ? Ok(dto) : ReviewNotFound();
    }

    /// <summary>Xóa đánh giá: chủ đánh giá hoặc Admin.</summary>
    [HttpDelete("reviews/{reviewId:int}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int reviewId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var isAdmin = User.IsInRole(AppRoles.Admin);

        var deleted = await db.Reviews
            .Where(r => r.Id == reviewId && (isAdmin || r.UserId == userId))
            .ExecuteDeleteAsync(ct);
        return deleted == 0 ? ReviewNotFound() : NoContent();
    }

    private Task<bool> HasDeliveredOrderAsync(string userId, int productId, CancellationToken ct) =>
        db.OrderItems.AnyAsync(i =>
            i.ProductId == productId
            && i.Order.UserId == userId
            && i.Order.OrderStatus == OrderStatus.Delivered, ct);

    private async Task<ReviewDto?> LoadDtoAsync(int reviewId, string userId, CancellationToken ct)
    {
        var dto = await db.Reviews
            .AsNoTracking()
            .Where(r => r.Id == reviewId)
            .Select(r => new ReviewDto(r.Id, r.ProductId, r.Rating, r.Comment, r.User.FullName,
                r.CreatedAt, r.UpdatedAt, r.UserId == userId))
            .FirstOrDefaultAsync(ct);
        return dto is null ? null : WithDisplayName(dto);
    }

    private static ReviewDto WithDisplayName(ReviewDto dto) =>
        string.IsNullOrWhiteSpace(dto.UserName) ? dto with { UserName = "Khách hàng" } : dto;

    private static ObjectResult ProductNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "PRODUCT_NOT_FOUND", "Không tìm thấy sản phẩm.");

    private static ObjectResult ReviewNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "REVIEW_NOT_FOUND", "Không tìm thấy đánh giá.");

    private static ObjectResult ReviewExists() =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "REVIEW_EXISTS",
            "Bạn đã đánh giá sản phẩm này. Hãy sửa đánh giá cũ.");
}
