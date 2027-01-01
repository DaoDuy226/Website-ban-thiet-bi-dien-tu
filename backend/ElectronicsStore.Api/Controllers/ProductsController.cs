using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Catalog;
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
        var rows = await CatalogReader.LoadIndexAsync(db, query.Sort, ct);
        var filter = new CatalogFilter(query);

        // 1. Lọc rồi sắp xếp
        var matched = rows
            .Where(r => filter.Matches(r))
            .Select(r => new CatalogMatch(r, filter.MatchingVariants(r)));
        var sorted = CatalogSorter.Sort(matched, query.Sort);

        // 2. Phân trang (trang vượt quá thì trả trang cuối), chỉ nạp đầy đủ các sản phẩm của trang này
        var totalCount = sorted.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)query.PageSize));
        var page = Math.Min(query.Page, totalPages);
        var pageIds = sorted
            .Skip((page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => x.Row.Product.Id)
            .ToList();
        var pageRows = (await CatalogReader.LoadActiveAsync(db, ct, pageIds)).ToDictionary(r => r.Product.Id);
        var items = pageIds
            .Where(pageRows.ContainsKey)   // sản phẩm vừa bị ẩn giữa hai lần đọc thì bỏ qua
            .Select(id => CatalogMapper.ToListItem(pageRows[id], filter.MatchingVariants(pageRows[id]), Request))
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
        var defaultVariant = CatalogMapper.PickDefault(row, variants);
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
            flashEndsAt,
            DimensionParser.Parse(p.Specifications, p.Category.Slug)));
    }

    private ObjectResult ProductNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "PRODUCT_NOT_FOUND", "Không tìm thấy sản phẩm.");
}
