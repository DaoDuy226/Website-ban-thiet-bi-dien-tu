using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Danh mục sản phẩm cho menu, trang chủ và bộ lọc. Ai cũng xem được.</summary>
[ApiController]
[Route("api/categories")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class CategoriesController(AppDbContext db) : ControllerBase
{
    /// <summary>Danh sách danh mục đang hoạt động, kèm số sản phẩm đang bán.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CategoryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> GetAll(CancellationToken ct)
    {
        var items = await db.Categories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.ParentId ?? c.Id)
            .ThenBy(c => c.Id)
            .Select(c => new CategoryDto(
                c.Id,
                c.Name,
                c.Slug,
                // Danh mục cha đang ẩn thì coi như danh mục gốc, không lộ id của nó
                c.Parent != null && c.Parent.IsActive ? c.ParentId : null,
                c.Products.Count(p => p.IsActive && p.Variants.Any(v => v.IsActive))))
            .ToListAsync(ct);

        return Ok(items);
    }

    /// <summary>Một danh mục theo slug, ví dụ "dien-thoai".</summary>
    [HttpGet("{slug}")]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryDto>> GetBySlug(string slug, CancellationToken ct)
    {
        var item = await db.Categories
            .AsNoTracking()
            .Where(c => c.IsActive && c.Slug == slug)
            .Select(c => new CategoryDto(
                c.Id,
                c.Name,
                c.Slug,
                // Danh mục cha đang ẩn thì coi như danh mục gốc, không lộ id của nó
                c.Parent != null && c.Parent.IsActive ? c.ParentId : null,
                c.Products.Count(p => p.IsActive && p.Variants.Any(v => v.IsActive))))
            .FirstOrDefaultAsync(ct);

        if (item is null)
        {
            return ApiProblem.Create(StatusCodes.Status404NotFound, "CATEGORY_NOT_FOUND",
                "Không tìm thấy danh mục.");
        }

        return Ok(item);
    }
}
