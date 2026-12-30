using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Thương hiệu cho bộ lọc và trang chủ. Ai cũng xem được.</summary>
[ApiController]
[Route("api/brands")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class BrandsController(AppDbContext db) : ControllerBase
{
    /// <summary>
    /// Danh sách thương hiệu. Truyền ?category=dien-thoai để chỉ lấy hãng có sản phẩm trong danh mục đó
    /// (ProductCount lúc này cũng chỉ đếm trong danh mục đó và danh mục con).
    /// </summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<BrandDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BrandDto>>> GetAll([FromQuery] string? category, CancellationToken ct)
    {
        var hasCategory = !string.IsNullOrWhiteSpace(category) && category != "all";

        var items = await db.Brands
            .AsNoTracking()
            .OrderBy(b => b.Name)
            .Select(b => new BrandDto(
                b.Id,
                b.Name,
                b.Slug,
                b.LogoUrl,
                b.Products.Count(p => p.IsActive && p.Category.IsActive && p.Variants.Any(v => v.IsActive)
                    && (!hasCategory || p.Category.Slug == category
                        || (p.Category.Parent != null && p.Category.Parent.Slug == category)))))
            .ToListAsync(ct);

        if (hasCategory)
        {
            items = items.Where(b => b.ProductCount > 0).ToList();
        }

        return Ok(items.Select(b => b with { LogoUrl = Request.ToAbsoluteUrl(b.LogoUrl) }).ToList());
    }

    /// <summary>Một thương hiệu theo slug, ví dụ "apple".</summary>
    [HttpGet("{slug}")]
    [ProducesResponseType<BrandDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BrandDto>> GetBySlug(string slug, CancellationToken ct)
    {
        var item = await db.Brands
            .AsNoTracking()
            .Where(b => b.Slug == slug)
            .Select(b => new BrandDto(
                b.Id,
                b.Name,
                b.Slug,
                b.LogoUrl,
                b.Products.Count(p => p.IsActive && p.Category.IsActive && p.Variants.Any(v => v.IsActive))))
            .FirstOrDefaultAsync(ct);

        if (item is null)
        {
            return ApiProblem.Create(StatusCodes.Status404NotFound, "BRAND_NOT_FOUND",
                "Không tìm thấy thương hiệu.");
        }

        return Ok(item with { LogoUrl = Request.ToAbsoluteUrl(item.LogoUrl) });
    }
}
