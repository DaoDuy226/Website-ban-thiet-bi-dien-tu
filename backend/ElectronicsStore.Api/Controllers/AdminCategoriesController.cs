using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Admin thêm, sửa, ẩn, xóa danh mục. Chỉ Admin.</summary>
[ApiController]
[Route("api/admin/categories")]
[Authorize(Roles = AppRoles.Admin)]
[Produces("application/json")]
public sealed class AdminCategoriesController(AppDbContext db) : ControllerBase
{
    /// <summary>Tất cả danh mục, kể cả đang ẩn. Danh mục cha đứng trước danh mục con.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AdminCategoryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AdminCategoryDto>>> GetAll(CancellationToken ct)
    {
        var items = await Project(db.Categories.AsNoTracking()).ToListAsync(ct);

        // Sắp xếp trong bộ nhớ (ít dòng): nhóm theo danh mục gốc, cha trước con, rồi theo tên
        return Ok(items
            .OrderBy(c => c.ParentId ?? c.Id)
            .ThenBy(c => c.ParentId.HasValue)
            .ThenBy(c => c.Name)
            .ToList());
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<AdminCategoryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminCategoryDto>> GetById(int id, CancellationToken ct)
    {
        var item = await FindDtoAsync(id, ct);
        return item is null ? NotFoundProblem() : Ok(item);
    }

    /// <summary>Thêm danh mục. Slug bỏ trống thì tự tạo từ tên.</summary>
    [HttpPost]
    [ProducesResponseType<AdminCategoryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminCategoryDto>> Create(AdminCategoryRequest request, CancellationToken ct)
    {
        var category = new Category();
        var error = await ApplyAsync(category, request, ct);
        if (error is not null)
        {
            return error;
        }

        db.Categories.Add(category);
        var saveError = await TrySaveAsync(category, ct);
        if (saveError is not null)
        {
            return saveError;
        }

        var dto = await FindDtoAsync(category.Id, ct);
        return CreatedAtAction(nameof(GetById), new { id = category.Id }, dto);
    }

    /// <summary>Sửa danh mục (tên, slug, danh mục cha, ẩn/hiện).</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<AdminCategoryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<AdminCategoryDto>> Update(int id, AdminCategoryRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Hai admin cùng lúc đặt A làm cha của B và B làm cha của A thì từng yêu cầu đều hợp lệ,
        // nên phải kiểm tra và lưu lần lượt.
        if (request.ParentId is not null && !await SqlAppLock.TryAcquireAsync(db, SqlAppLock.CategoryTree, ct))
        {
            return ApiProblem.Create(StatusCodes.Status503ServiceUnavailable, "CATEGORY_BUSY",
                "Danh mục đang được người khác cập nhật. Vui lòng thử lại.");
        }

        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (category is null)
        {
            return NotFoundProblem();
        }

        var error = await ApplyAsync(category, request, ct);
        if (error is not null)
        {
            return error;
        }

        var saveError = await TrySaveAsync(category, ct);
        if (saveError is not null)
        {
            return saveError;
        }
        await transaction.CommitAsync(ct);
        return await FindDtoAsync(id, ct) is { } dto ? Ok(dto) : NotFoundProblem();
    }

    /// <summary>
    /// Xóa danh mục. Chỉ xóa được khi không còn sản phẩm và danh mục con;
    /// nếu còn thì trả 409, admin nên ẩn danh mục (isActive = false) thay vì xóa.
    /// </summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var info = await db.Categories
            .Where(c => c.Id == id)
            .Select(c => new { c.Id, ProductCount = c.Products.Count(), ChildCount = c.Children.Count() })
            .FirstOrDefaultAsync(ct);

        if (info is null)
        {
            return NotFoundProblem();
        }
        if (info.ProductCount > 0)
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "CATEGORY_IN_USE",
                $"Danh mục đang có {info.ProductCount} sản phẩm, không thể xóa. Hãy chuyển sản phẩm sang danh mục khác hoặc ẩn danh mục.");
        }
        if (info.ChildCount > 0)
        {
            return HasChildren();
        }

        try
        {
            return await db.Categories.Where(c => c.Id == id).ExecuteDeleteAsync(ct) == 0 ? NotFoundProblem() : NoContent();
        }
        catch (Exception ex) when (DbErrors.Violates(ex, DbErrors.ProductCategory))
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "CATEGORY_IN_USE",
                "Danh mục vừa có thêm sản phẩm nên không thể xóa. Hãy tải lại trang.");
        }
        catch (Exception ex) when (DbErrors.Violates(ex, DbErrors.CategoryParent))
        {
            return HasChildren();
        }
    }

    /// <summary>Lưu DB. Trả về lỗi nếu dữ liệu vừa bị người khác thay đổi sau bước kiểm tra, null nếu ổn.</summary>
    private async Task<ObjectResult?> TrySaveAsync(Category category, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFoundProblem();   // vừa bị admin khác xóa
        }
        catch (DbUpdateException ex) when (DbErrors.Violates(ex, DbErrors.CategorySlug))
        {
            return SlugTaken(category.Slug);
        }
        catch (DbUpdateException ex) when (DbErrors.Violates(ex, DbErrors.CategoryParent))
        {
            return InvalidField("parentId", "Danh mục cha không tồn tại.");
        }
    }

    /// <summary>Kiểm tra dữ liệu rồi gán vào entity. Trả về lỗi nếu không hợp lệ, null nếu ổn.</summary>
    private async Task<ObjectResult?> ApplyAsync(Category category, AdminCategoryRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        if (name.Length == 0)
        {
            return InvalidField("name", "Vui lòng nhập tên danh mục.");
        }

        var slug = SlugHelper.ToSlug(string.IsNullOrWhiteSpace(request.Slug) ? name : request.Slug);
        if (slug.Length == 0)
        {
            return InvalidField("slug", "Slug chỉ gồm chữ không dấu, số và dấu gạch ngang.");
        }

        if (await db.Categories.AnyAsync(c => c.Slug == slug && c.Id != category.Id, ct))
        {
            return SlugTaken(slug);
        }

        if (request.ParentId is int parentId)
        {
            if (parentId == category.Id)
            {
                return InvalidField("parentId", "Danh mục không thể là cha của chính nó.");
            }

            var parents = await db.Categories.AsNoTracking()
                .Select(c => new { c.Id, c.ParentId })
                .ToDictionaryAsync(c => c.Id, c => c.ParentId, ct);

            if (!parents.ContainsKey(parentId))
            {
                return InvalidField("parentId", "Danh mục cha không tồn tại.");
            }

            // Không cho chọn danh mục con/cháu của mình làm cha (tạo vòng lặp)
            if (CategoryTree.WouldCreateCycle(parents, category.Id, parentId))
            {
                return InvalidField("parentId", "Không thể chọn danh mục này làm danh mục cha vì sẽ tạo thành vòng lặp.");
            }
        }

        category.Name = name;
        category.Slug = slug;
        category.ParentId = request.ParentId;
        category.IsActive = request.IsActive;
        return null;
    }

    private static IQueryable<AdminCategoryDto> Project(IQueryable<Category> query) =>
        query.Select(c => new AdminCategoryDto(
            c.Id,
            c.Name,
            c.Slug,
            c.ParentId,
            c.Parent == null ? null : c.Parent.Name,
            c.IsActive,
            c.Products.Count(),
            c.Children.Count()));

    private Task<AdminCategoryDto?> FindDtoAsync(int id, CancellationToken ct) =>
        Project(db.Categories.AsNoTracking().Where(c => c.Id == id)).FirstOrDefaultAsync(ct);

    private static ObjectResult SlugTaken(string slug) =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "SLUG_TAKEN",
            $"Slug \"{slug}\" đã được dùng cho danh mục khác.");

    private static ObjectResult HasChildren() =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "CATEGORY_HAS_CHILDREN",
            "Danh mục đang có danh mục con, hãy xóa hoặc chuyển danh mục con trước.");

    private static ObjectResult NotFoundProblem() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "CATEGORY_NOT_FOUND", "Không tìm thấy danh mục.");

    private static ObjectResult InvalidField(string field, string message) =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
            new Dictionary<string, string[]> { [field] = [message] });
}
