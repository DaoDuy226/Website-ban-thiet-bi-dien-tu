using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Engagement;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Danh sách yêu thích của khách hàng đang đăng nhập.</summary>
[ApiController]
[Route("api/wishlist")]
[Authorize(Roles = AppRoles.Customer)]
[Produces("application/json")]
public sealed class WishlistController(AppDbContext db) : ControllerBase
{
    private string UserId => User.GetUserId()!;

    /// <summary>Trang Yêu thích: sản phẩm mới thêm lên đầu. Sản phẩm đã ngừng bán sẽ không hiện.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<WishlistItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<WishlistItemDto>>> GetAll(CancellationToken ct)
    {
        var saved = await db.WishlistItems
            .AsNoTracking()
            .Where(w => w.UserId == UserId)
            .OrderByDescending(w => w.CreatedAt).ThenByDescending(w => w.Id)
            .Select(w => new { w.ProductId, w.CreatedAt })
            .ToListAsync(ct);

        var rows = await CatalogReader.LoadActiveAsync(db, ct, saved.Select(s => s.ProductId).ToList());
        var byId = rows.ToDictionary(r => r.Product.Id);

        var items = saved
            .Where(s => byId.ContainsKey(s.ProductId))
            .Select(s =>
            {
                var row = byId[s.ProductId];
                var p = row.Product;
                return new WishlistItemDto(
                    p.Id,
                    p.Name,
                    p.Slug,
                    Request.ToAbsoluteUrl(p.ThumbnailUrl),
                    p.Brand.Name,
                    p.Variants.Min(v => v.Price),
                    p.Variants.Max(v => CatalogMapper.DiscountPercent(v)),
                    p.Variants.Any(v => v.StockQuantity > 0),
                    row.Rating,
                    row.ReviewCount,
                    s.CreatedAt);
            })
            .ToList();

        return Ok(items);
    }

    /// <summary>Chỉ danh sách productId: dùng để tô đỏ icon trái tim trên thẻ sản phẩm.</summary>
    [HttpGet("ids")]
    [ProducesResponseType<IReadOnlyList<int>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<int>>> GetIds(CancellationToken ct) =>
        Ok(await LoadIdsAsync(ct));

    /// <summary>Thêm vào yêu thích. Đã có rồi thì giữ nguyên (200). Trả về danh sách productId mới.</summary>
    [HttpPost]
    [ProducesResponseType<IReadOnlyList<int>>(StatusCodes.Status201Created)]
    [ProducesResponseType<IReadOnlyList<int>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Add(AddWishlistRequest request, CancellationToken ct)
    {
        if (!await db.Products.VisibleToCustomers().AnyAsync(p => p.Id == request.ProductId, ct))
        {
            return ProductNotFound();
        }

        var exists = await db.WishlistItems.AnyAsync(w => w.UserId == UserId && w.ProductId == request.ProductId, ct);
        if (exists)
        {
            return Ok(await LoadIdsAsync(ct));
        }

        db.WishlistItems.Add(new WishlistItem { UserId = UserId, ProductId = request.ProductId });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.Violates(ex, DbErrors.WishlistProduct))
        {
            return ProductNotFound();   // sản phẩm vừa bị xóa
        }
        catch (DbUpdateException ex) when (DbErrors.Violates(ex, DbErrors.WishlistUnique))
        {
            // Bấm 2 lần liên tiếp: lần sau vướng chỉ mục duy nhất, coi như đã thêm
            return Ok(await LoadIdsAsync(ct));
        }

        return StatusCode(StatusCodes.Status201Created, await LoadIdsAsync(ct));
    }

    /// <summary>Bỏ khỏi yêu thích. Không có trong danh sách cũng trả 204.</summary>
    [HttpDelete("{productId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Remove(int productId, CancellationToken ct)
    {
        await db.WishlistItems.Where(w => w.UserId == UserId && w.ProductId == productId).ExecuteDeleteAsync(ct);
        return NoContent();
    }

    private static ObjectResult ProductNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "PRODUCT_NOT_FOUND", "Không tìm thấy sản phẩm.");

    private async Task<List<int>> LoadIdsAsync(CancellationToken ct) =>
        await db.WishlistItems
            .AsNoTracking()
            // Bỏ qua sản phẩm đã ẩn, để số lượng khớp với danh sách ở GET /api/wishlist
            .Where(w => w.UserId == UserId
                        && w.Product.IsActive && w.Product.Category.IsActive && w.Product.Variants.Any(v => v.IsActive))
            .OrderByDescending(w => w.CreatedAt)
            .Select(w => w.ProductId)
            .ToListAsync(ct);
}
