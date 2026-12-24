using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Marketing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Banner trang chủ cho khách, không cần đăng nhập.</summary>
[ApiController]
[Route("api/banners")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class BannersController(AppDbContext db) : ControllerBase
{
    /// <summary>Banner đang hiện: đang bật và nằm trong khoảng StartsAt–EndsAt (nếu có). Sắp theo SortOrder.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<BannerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BannerDto>>> GetActive(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var banners = await db.Banners
            .AsNoTracking()
            .Where(b => b.IsActive
                && (b.StartsAt == null || b.StartsAt <= now)
                && (b.EndsAt == null || b.EndsAt > now))
            .OrderBy(b => b.SortOrder).ThenBy(b => b.Id)
            .ToListAsync(ct);

        return Ok(banners
            .Select(b => new BannerDto(b.Id, b.Title, b.Subtitle, Request.ToAbsoluteUrl(b.ImageUrl)!, b.LinkUrl, b.SortOrder))
            .ToList());
    }
}
