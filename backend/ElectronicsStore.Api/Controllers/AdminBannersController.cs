using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Marketing;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Quản lý banner trang chủ: thêm, sửa, xóa, bật/tắt, sắp xếp, upload ảnh. Admin hoặc Marketing.</summary>
[ApiController]
[Route("api/admin/banners")]
[Authorize(Roles = AppRoles.AdminOrMarketing)]
[Produces("application/json")]
public sealed class AdminBannersController(
    AppDbContext db, IImageStorage storage, ImageReferences imageRefs) : ControllerBase
{
    private const string ImageFolder = "banners";

    /// <summary>Tất cả banner (cả đang tắt, chưa tới giờ, đã hết hạn), sắp theo SortOrder.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AdminBannerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AdminBannerDto>>> GetAll(CancellationToken ct)
    {
        var banners = await db.Banners
            .AsNoTracking()
            .OrderBy(b => b.SortOrder).ThenBy(b => b.Id)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        return Ok(banners.Select(b => ToDto(b, now)).ToList());
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<AdminBannerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminBannerDto>> GetById(int id, CancellationToken ct)
    {
        var banner = await db.Banners.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, ct);
        return banner is null ? NotFoundProblem() : Ok(ToDto(banner, DateTime.UtcNow));
    }

    /// <summary>
    /// Thêm banner. Ảnh: upload trước bằng POST /api/admin/banners/image, lấy "path" gửi vào imageUrl.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<AdminBannerDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminBannerDto>> Create(AdminBannerRequest request, CancellationToken ct)
    {
        var error = Validate(request);
        if (error is not null)
        {
            return error;
        }

        using var imageLock = await imageRefs.LockAsync(ct);
        var image = await imageRefs.ResolveAsync(request.ImageUrl, null, Request.Host, Request.PathBase, ct);
        if (image.Url is null)
        {
            return InvalidField("imageUrl", image.Error ?? "Vui lòng chọn ảnh banner.");
        }

        var banner = new Banner();
        Apply(banner, request, image.Url);
        banner.SortOrder = request.SortOrder
            ?? (await db.Banners.MaxAsync(b => (int?)b.SortOrder, ct) ?? -1) + 1;

        db.Banners.Add(banner);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = banner.Id }, ToDto(banner, DateTime.UtcNow));
    }

    /// <summary>Sửa banner. Gửi đủ các trường như khi tạo. Bỏ trống sortOrder thì giữ thứ tự cũ.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<AdminBannerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminBannerDto>> Update(int id, AdminBannerRequest request, CancellationToken ct)
    {
        using var imageLock = await imageRefs.LockAsync(ct);
        var banner = await db.Banners.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (banner is null)
        {
            return NotFoundProblem();
        }

        var error = Validate(request);
        if (error is not null)
        {
            return error;
        }

        var oldImage = banner.ImageUrl;
        var image = await imageRefs.ResolveAsync(request.ImageUrl, oldImage, Request.Host, Request.PathBase, ct);
        if (image.Url is null)
        {
            return InvalidField("imageUrl", image.Error ?? "Vui lòng chọn ảnh banner.");
        }
        Apply(banner, request, image.Url);
        if (request.SortOrder is { } sortOrder)
        {
            banner.SortOrder = sortOrder;
        }
        banner.UpdatedAt = DateTime.UtcNow;

        if (!await TrySaveAsync(ct))
        {
            return NotFoundProblem();
        }
        if (oldImage != banner.ImageUrl)
        {
            await imageRefs.CleanupAsync([oldImage], ImageReferences.BannerFolders);
        }

        return Ok(ToDto(banner, DateTime.UtcNow));
    }

    /// <summary>Bật hoặc tắt banner. Body: { "isActive": false }</summary>
    [HttpPatch("{id:int}/active")]
    [ProducesResponseType<AdminBannerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminBannerDto>> SetActive(int id, SetBannerActiveRequest request, CancellationToken ct)
    {
        var banner = await db.Banners.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (banner is null)
        {
            return NotFoundProblem();
        }

        banner.IsActive = request.IsActive!.Value;
        banner.UpdatedAt = DateTime.UtcNow;
        if (!await TrySaveAsync(ct))
        {
            return NotFoundProblem();
        }

        return Ok(ToDto(banner, DateTime.UtcNow));
    }

    /// <summary>
    /// Đổi thứ tự hiển thị. Body: { "ids": [3, 1, 2] } gồm id của TẤT CẢ banner, mỗi id một lần.
    /// Banner đầu danh sách có SortOrder = 0. Trả về danh sách sau khi sắp xếp.
    /// </summary>
    [HttpPut("order")]
    [ProducesResponseType<IReadOnlyList<AdminBannerDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IReadOnlyList<AdminBannerDto>>> Reorder(ReorderBannersRequest request, CancellationToken ct)
    {
        // Thêm, xóa và sắp xếp banner dùng chung một khóa nên danh sách không đổi trong lúc đang sắp xếp
        using var bannerLock = await imageRefs.LockAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var banners = await db.Banners.ToListAsync(ct);

        if (!IsSameBannerSet(request.Ids, banners.Select(b => b.Id).ToList()))
        {
            return InvalidField("ids",
                "Danh sách id phải gồm đủ tất cả banner, mỗi id một lần. Tải lại danh sách rồi thử lại.");
        }

        var now = DateTime.UtcNow;
        var byId = banners.ToDictionary(b => b.Id);
        for (var i = 0; i < request.Ids.Count; i++)
        {
            var banner = byId[request.Ids[i]];
            if (banner.SortOrder != i)
            {
                banner.SortOrder = i;
                banner.UpdatedAt = now;
            }
        }
        if (!await TrySaveAsync(ct))
        {
            return ListChanged();
        }

        // Kiểm tra lại trước khi commit, phòng khi danh sách bị đổi từ ngoài tiến trình này (server khác, sửa thẳng DB).
        // Return ở đây thì transaction tự rollback.
        var currentIds = await db.Banners.AsNoTracking().Select(b => b.Id).ToListAsync(ct);
        if (!IsSameBannerSet(request.Ids, currentIds))
        {
            return ListChanged();
        }
        await transaction.CommitAsync(ct);

        return Ok(request.Ids.Select(id => ToDto(byId[id], now)).ToList());
    }

    /// <summary>Xóa banner. Ảnh đã upload của banner cũng bị xóa nếu không còn bản ghi nào dùng.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        using var imageLock = await imageRefs.LockAsync(ct);
        var banner = await db.Banners.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (banner is null)
        {
            return NotFoundProblem();
        }

        db.Banners.Remove(banner);
        if (!await TrySaveAsync(ct))
        {
            return NotFoundProblem();
        }
        await imageRefs.CleanupAsync([banner.ImageUrl], ImageReferences.BannerFolders);

        return NoContent();
    }

    /// <summary>
    /// Upload ảnh banner (multipart/form-data, tên trường "file", JPG/PNG/WEBP, tối đa 5 MB).
    /// Trả về path để gửi vào imageUrl khi tạo/sửa banner, và url để xem trước.
    /// </summary>
    [HttpPost("image")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [ProducesResponseType<UploadedImageDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UploadImage([FromForm] UploadImageRequest request, CancellationToken ct)
    {
        var error = await ImageUploadRules.ValidateAsync(request.File, ct);
        if (error is not null)
        {
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "INVALID_IMAGE", error);
        }

        var path = await storage.SaveAsync(request.File, ImageFolder, ct);
        return StatusCode(StatusCodes.Status201Created, new UploadedImageDto(path, Request.ToAbsoluteUrl(path)!));
    }

    private static ObjectResult? Validate(AdminBannerRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            return InvalidField("title", "Vui lòng nhập tiêu đề banner.");
        }
        if (!string.IsNullOrWhiteSpace(request.LinkUrl) && !IsValidLinkUrl(request.LinkUrl.Trim()))
        {
            return InvalidField("linkUrl",
                "Link không hợp lệ. Dùng đường dẫn trong web bắt đầu bằng / (ví dụ /products/iphone-16) hoặc link http(s)://.");
        }
        if (request.StartsAt is { } start && request.EndsAt is { } end && start > end)
        {
            return InvalidField("endsAt", "Thời gian kết thúc phải sau hoặc bằng thời gian bắt đầu.");
        }
        return null;
    }

    private static bool IsValidLinkUrl(string value) =>
        (value.StartsWith('/') && !value.StartsWith("//") && !value.Contains('\\'))
        || IsHttpUrl(value);

    private static bool IsHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static void Apply(Banner banner, AdminBannerRequest request, string imageUrl)
    {
        banner.Title = request.Title.Trim();
        banner.Subtitle = string.IsNullOrWhiteSpace(request.Subtitle) ? null : request.Subtitle.Trim();
        banner.ImageUrl = imageUrl;
        banner.LinkUrl = string.IsNullOrWhiteSpace(request.LinkUrl) ? null : request.LinkUrl.Trim();
        banner.IsActive = request.IsActive;
        banner.StartsAt = request.StartsAt?.UtcDateTime;
        banner.EndsAt = request.EndsAt?.UtcDateTime;
    }

    /// <summary>Danh sách gửi lên có gồm đúng tất cả banner, mỗi id một lần không.</summary>
    internal static bool IsSameBannerSet(IReadOnlyCollection<int> requestedIds, IReadOnlyCollection<int> bannerIds) =>
        requestedIds.Count == bannerIds.Count && requestedIds.ToHashSet().SetEquals(bannerIds);

    private static ObjectResult ListChanged() =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "BANNER_LIST_CHANGED",
            "Danh sách banner vừa thay đổi. Tải lại danh sách rồi thử lại.");

    /// <summary>Lưu thay đổi. Trả về false nếu banner vừa bị người khác xóa.</summary>
    private async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    private AdminBannerDto ToDto(Banner b, DateTime now) => new(
        b.Id,
        b.Title,
        b.Subtitle,
        b.ImageUrl,
        Request.ToAbsoluteUrl(b.ImageUrl)!,
        b.LinkUrl,
        b.SortOrder,
        b.IsActive,
        AsUtc(b.StartsAt),
        AsUtc(b.EndsAt),
        StatusOf(b, now),
        AsUtc(b.CreatedAt)!.Value,
        AsUtc(b.UpdatedAt));

    private static string StatusOf(Banner b, DateTime now) =>
        !b.IsActive ? "hidden"
        : b.StartsAt > now ? "scheduled"
        : b.EndsAt <= now ? "expired"
        : "running";

    // SQL Server không lưu múi giờ, giá trị luôn là UTC
    private static DateTime? AsUtc(DateTime? value) =>
        value is null ? null : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);

    private static ObjectResult NotFoundProblem() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "BANNER_NOT_FOUND", "Không tìm thấy banner.");

    private static ObjectResult InvalidField(string field, string message) =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
            new Dictionary<string, string[]> { [field] = [message] });
}
