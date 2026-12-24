using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Danh sách sản phẩm (lọc, sắp xếp, phân trang, tìm kiếm) và chi tiết sản phẩm. Ai cũng xem được.</summary>
[ApiController]
[Route("api/products")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class ProductsController(AppDbContext db) : ControllerBase
{
    /// <summary>
    /// Trang danh mục. Ví dụ:
    /// GET /api/products?category=dien-thoai&amp;brands=apple,samsung&amp;minPrice=10000000&amp;sort=price-asc&amp;page=1&amp;pageSize=9
    /// </summary>
    [HttpGet]
    [ProducesResponseType<ProductListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProductListResponse>> GetList([FromQuery] ProductQuery query, CancellationToken ct)
    {
        var rows = await CatalogReader.LoadActiveAsync(db, ct);
        var filter = new CatalogFilter(query);

        // 1. Lọc rồi sắp xếp
        var matched = rows
            .Where(r => filter.Matches(r))
            .Select(r => (Row: r, Variants: filter.MatchingVariants(r)))
            .ToList();
        var sorted = Sort(matched, query.Sort);

        // 2. Phân trang (trang vượt quá thì trả trang cuối)
        var totalCount = sorted.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)query.PageSize));
        var page = Math.Min(query.Page, totalPages);
        var items = sorted
            .Skip((page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => CatalogMapper.ToListItem(x.Row, x.Variants, Request))
            .ToList();

        // 3. Đếm số sản phẩm theo danh mục / hãng với các bộ lọc còn lại (để hiện cạnh ô tích)
        var categoryCounts = new Dictionary<string, int> { ["all"] = 0 };
        var brandCounts = new Dictionary<string, int>();
        foreach (var row in rows)
        {
            if (filter.Matches(row, ignoreCategory: true))
            {
                categoryCounts["all"]++;
                var slug = row.Product.Category.Slug;
                categoryCounts[slug] = categoryCounts.GetValueOrDefault(slug) + 1;
                var parentSlug = row.Product.Category.Parent?.Slug;
                if (parentSlug is not null)
                {
                    categoryCounts[parentSlug] = categoryCounts.GetValueOrDefault(parentSlug) + 1;
                }
            }

            if (filter.Matches(row, ignoreBrands: true))
            {
                var slug = row.Product.Brand.Slug;
                brandCounts[slug] = brandCounts.GetValueOrDefault(slug) + 1;
            }
        }

        return Ok(new ProductListResponse(page, query.PageSize, totalCount, totalPages, items,
            new CatalogFacetsDto(categoryCounts, brandCounts)));
    }

    /// <summary>Chi tiết sản phẩm theo slug, ví dụ GET /api/products/apple-iphone-16</summary>
    [HttpGet("{slug}")]
    [ProducesResponseType<ProductDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDetailDto>> GetBySlug(string slug, CancellationToken ct)
    {
        var id = await db.Products
            .AsNoTracking()
            .Where(p => p.Slug == slug)
            .Select(p => (int?)p.Id)
            .FirstOrDefaultAsync(ct);

        if (id is null)
        {
            return ProductNotFound();
        }

        return await BuildDetailAsync(id.Value, ct);
    }

    /// <summary>Chi tiết sản phẩm theo Id (dùng cho giỏ hàng, so sánh, yêu thích khi chỉ có productId).</summary>
    [HttpGet("by-id/{id:int}")]
    [ProducesResponseType<ProductDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ActionResult<ProductDetailDto>> GetById(int id, CancellationToken ct) => BuildDetailAsync(id, ct);

    private async Task<ActionResult<ProductDetailDto>> BuildDetailAsync(int id, CancellationToken ct)
    {
        var row = (await CatalogReader.LoadActiveAsync(db, ct, [id])).FirstOrDefault();
        if (row is null)
        {
            return ProductNotFound();
        }

        var images = await db.ProductImages
            .AsNoTracking()
            .Where(i => i.ProductId == id)
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
            .ToListAsync(ct);

        var p = row.Product;
        var variants = p.Variants.ToList();
        var defaultVariant = CatalogMapper.PickDefault(variants);
        var (flashPrice, flashEndsAt) = CatalogMapper.FlashSummary(row, variants);

        return Ok(new ProductDetailDto(
            p.Id,
            p.Name,
            p.Slug,
            p.CategoryId,
            p.Category.Slug,
            p.Category.Name,
            p.BrandId,
            p.Brand.Slug,
            p.Brand.Name,
            p.ShortDescription,
            p.Description,
            Request.ToAbsoluteUrl(p.ThumbnailUrl),
            variants.Min(v => v.Price),
            variants.Max(v => v.Price),
            variants.Any(v => v.StockQuantity > 0),
            row.Rating,
            row.ReviewCount,
            row.SoldCount,
            p.CreatedAt,
            row.Specs,
            images.Select(i => new ProductImageDto(i.Id, Request.ToAbsoluteUrl(i.Url)!, i.SortOrder)).ToList(),
            variants.Select(v => v.ToDto(Request, row.FlashFor(v))).ToList(),
            defaultVariant?.ToDto(Request, row.FlashFor(defaultVariant)),
            flashPrice,
            flashEndsAt));
    }

    private static List<(CatalogProductRow Row, List<ProductVariant> Variants)> Sort(
        List<(CatalogProductRow Row, List<ProductVariant> Variants)> list, string? sort)
    {
        static long MinPrice((CatalogProductRow Row, List<ProductVariant> Variants) x) =>
            x.Variants.Count > 0 ? x.Variants.Min(v => v.Price) : long.MaxValue;

        static int MaxDiscount((CatalogProductRow Row, List<ProductVariant> Variants) x) =>
            x.Variants.Count > 0 ? x.Variants.Max(v => CatalogMapper.DiscountPercent(v)) : 0;

        return sort switch
        {
            "price-asc" => list.OrderBy(MinPrice).ThenBy(x => x.Row.Product.Id).ToList(),
            "price-desc" => list.OrderByDescending(MinPrice).ThenBy(x => x.Row.Product.Id).ToList(),
            "newest" => list.OrderByDescending(x => x.Row.Product.CreatedAt).ThenByDescending(x => x.Row.Product.Id).ToList(),
            "rating-desc" => list.OrderByDescending(x => x.Row.Rating).ThenByDescending(x => x.Row.ReviewCount)
                .ThenBy(x => x.Row.Product.Id).ToList(),
            "discount-desc" => list.OrderByDescending(MaxDiscount).ThenBy(x => x.Row.Product.Id).ToList(),
            // "featured" (Phổ biến): bán chạy trước, rồi điểm đánh giá
            _ => list.OrderByDescending(x => x.Row.SoldCount).ThenByDescending(x => x.Row.Rating)
                .ThenBy(x => x.Row.Product.Id).ToList()
        };
    }

    private ObjectResult ProductNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "PRODUCT_NOT_FOUND", "Không tìm thấy sản phẩm.");
}
