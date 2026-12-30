using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Admin thêm, sửa, xóa thương hiệu. Chỉ Admin.</summary>
[ApiController]
[Route("api/admin/brands")]
[Authorize(Roles = AppRoles.Admin)]
[Produces("application/json")]
public sealed class AdminBrandsController(AppDbContext db, ImageReferences imageRefs) : ControllerBase
{
    /// <summary>Tất cả thương hiệu, sắp theo tên.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AdminBrandDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AdminBrandDto>>> GetAll(CancellationToken ct)
    {
        var items = await Project(db.Brands.AsNoTracking()).ToListAsync(ct);

        return Ok(items.OrderBy(b => b.Name).Select(WithAbsoluteLogo).ToList());
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<AdminBrandDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminBrandDto>> GetById(int id, CancellationToken ct)
    {
        var item = await FindDtoAsync(id, ct);
        return item is null ? NotFoundProblem() : Ok(item);
    }

    /// <summary>
    /// Thêm thương hiệu. Muốn có logo: upload trước bằng POST /api/admin/uploads/images?folder=brands,
    /// lấy "path" trả về gửi vào logoUrl.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<AdminBrandDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminBrandDto>> Create(AdminBrandRequest request, CancellationToken ct)
    {
        using var imageLock = await imageRefs.LockAsync(ct);
        var brand = new Brand();
        var error = await ApplyAsync(brand, request, ct);
        if (error is not null)
        {
            return error;
        }

        db.Brands.Add(brand);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.Violates(ex, DbErrors.BrandSlug))
        {
            return SlugTaken(brand.Slug);
        }

        var dto = await FindDtoAsync(brand.Id, ct);
        return CreatedAtAction(nameof(GetById), new { id = brand.Id }, dto);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType<AdminBrandDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminBrandDto>> Update(int id, AdminBrandRequest request, CancellationToken ct)
    {
        using var imageLock = await imageRefs.LockAsync(ct);
        var brand = await db.Brands.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (brand is null)
        {
            return NotFoundProblem();
        }

        var oldLogo = brand.LogoUrl;
        var error = await ApplyAsync(brand, request, ct);
        if (error is not null)
        {
            return error;
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFoundProblem();   // vừa bị admin khác xóa
        }
        catch (DbUpdateException ex) when (DbErrors.Violates(ex, DbErrors.BrandSlug))
        {
            return SlugTaken(brand.Slug);
        }
        if (oldLogo != brand.LogoUrl)
        {
            await imageRefs.CleanupAsync([oldLogo], ImageReferences.BrandFolders);
        }
        return await FindDtoAsync(id, ct) is { } dto ? Ok(dto) : NotFoundProblem();
    }

    /// <summary>Xóa thương hiệu. Còn sản phẩm thuộc thương hiệu thì trả 409.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        using var imageLock = await imageRefs.LockAsync(ct);
        var info = await db.Brands
            .Where(b => b.Id == id)
            .Select(b => new { b.Id, b.LogoUrl, ProductCount = b.Products.Count() })
            .FirstOrDefaultAsync(ct);

        if (info is null)
        {
            return NotFoundProblem();
        }
        if (info.ProductCount > 0)
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "BRAND_IN_USE",
                $"Thương hiệu đang có {info.ProductCount} sản phẩm, không thể xóa. Hãy chuyển sản phẩm sang thương hiệu khác trước.");
        }

        try
        {
            if (await db.Brands.Where(b => b.Id == id).ExecuteDeleteAsync(ct) == 0)
            {
                return NotFoundProblem();
            }
        }
        catch (Exception ex) when (DbErrors.Violates(ex, DbErrors.ProductBrand))
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "BRAND_IN_USE",
                "Thương hiệu vừa có thêm sản phẩm nên không thể xóa. Hãy tải lại trang.");
        }
        await imageRefs.CleanupAsync([info.LogoUrl], ImageReferences.BrandFolders);
        return NoContent();
    }

    private async Task<ObjectResult?> ApplyAsync(Brand brand, AdminBrandRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        if (name.Length == 0)
        {
            return InvalidField("name", "Vui lòng nhập tên thương hiệu.");
        }

        var slug = SlugHelper.ToSlug(string.IsNullOrWhiteSpace(request.Slug) ? name : request.Slug);
        if (slug.Length == 0)
        {
            return InvalidField("slug", "Slug chỉ gồm chữ không dấu, số và dấu gạch ngang.");
        }

        if (await db.Brands.AnyAsync(b => b.Slug == slug && b.Id != brand.Id, ct))
        {
            return SlugTaken(slug);
        }

        var logo = await imageRefs.ResolveAsync(request.LogoUrl, brand.LogoUrl, Request.Host, Request.PathBase, ct);
        if (logo.Error is not null)
        {
            return InvalidField("logoUrl", logo.Error);
        }

        brand.Name = name;
        brand.Slug = slug;
        brand.LogoUrl = logo.Url;
        return null;
    }

    private static IQueryable<AdminBrandDto> Project(IQueryable<Brand> query) =>
        query.Select(b => new AdminBrandDto(b.Id, b.Name, b.Slug, b.LogoUrl, b.Products.Count()));

    private async Task<AdminBrandDto?> FindDtoAsync(int id, CancellationToken ct)
    {
        var item = await Project(db.Brands.AsNoTracking().Where(b => b.Id == id)).FirstOrDefaultAsync(ct);
        return item is null ? null : WithAbsoluteLogo(item);
    }

    private AdminBrandDto WithAbsoluteLogo(AdminBrandDto b) => b with { LogoUrl = Request.ToAbsoluteUrl(b.LogoUrl) };

    private static ObjectResult SlugTaken(string slug) =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "SLUG_TAKEN",
            $"Slug \"{slug}\" đã được dùng cho thương hiệu khác.");

    private static ObjectResult NotFoundProblem() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "BRAND_NOT_FOUND", "Không tìm thấy thương hiệu.");

    private static ObjectResult InvalidField(string field, string message) =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
            new Dictionary<string, string[]> { [field] = [message] });
}
