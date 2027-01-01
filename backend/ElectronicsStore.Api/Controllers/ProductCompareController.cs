using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Services.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>So sánh 2 đến 4 sản phẩm. Ai cũng xem được (danh sách cần so sánh do front-end giữ).</summary>
[ApiController]
[Route("api/products/compare")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class ProductCompareController(AppDbContext db) : ControllerBase
{
    public const int MinItems = 2;
    public const int MaxItems = 4;

    /// <summary>Ví dụ GET /api/products/compare?ids=1,2,3</summary>
    [HttpGet]
    [ProducesResponseType<CompareResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CompareResponse>> Compare([FromQuery] string? ids, CancellationToken ct)
    {
        // 1. Đọc danh sách id, bỏ trùng, giữ thứ tự người dùng chọn
        var idList = new List<int>();
        foreach (var part in TextNormalizer.SplitCsv(ids))
        {
            if (!int.TryParse(part, out var id) || id <= 0)
            {
                return InvalidIds();
            }
            if (!idList.Contains(id))
            {
                idList.Add(id);
            }
        }

        if (idList.Count < MinItems || idList.Count > MaxItems)
        {
            return InvalidIds();
        }

        // 2. Nạp sản phẩm đang bán
        var rows = await CatalogReader.LoadActiveAsync(db, ct, idList);
        var missing = idList.Where(id => rows.All(r => r.Product.Id != id)).ToList();
        if (missing.Count > 0)
        {
            return ApiProblem.Create(StatusCodes.Status404NotFound, "PRODUCT_NOT_FOUND",
                $"Không tìm thấy sản phẩm có id: {string.Join(", ", missing)}.");
        }

        var ordered = idList.Select(id => rows.First(r => r.Product.Id == id)).ToList();

        var images = (await db.ProductImages
                .AsNoTracking()
                .Where(i => idList.Contains(i.ProductId))
                .OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
                .ToListAsync(ct))
            .ToLookup(i => i.ProductId);

        // 3. Các cột sản phẩm
        var products = ordered.Select(r =>
        {
            var p = r.Product;
            return new CompareProductDto(
                p.Id,
                p.Name,
                p.Slug,
                Request.ToAbsoluteUrl(p.ThumbnailUrl),
                p.Category.Slug,
                p.Category.Name,
                p.Brand.Name,
                p.Variants.Min(v => v.Price),
                p.Variants.Max(v => v.Price),
                p.Variants.Any(v => v.StockQuantity > 0),
                r.Rating,
                r.ReviewCount,
                r.Specs,
                p.Variants.Select(v => v.ToDto(Request, r.FlashFor(v))).ToList(),
                images[p.Id].Select(i => new ProductImageDto(i.Id, Request.ToAbsoluteUrl(i.Url)!, i.SortOrder)).ToList(),
                DimensionParser.Parse(p.Specifications, p.Category.Slug));
        }).ToList();

        // 4. Các dòng so sánh: vài dòng cố định, rồi mọi thông số theo thứ tự xuất hiện
        var rowsOut = new List<CompareRowDto>
        {
            BuildRow("brand", "Thương hiệu", products.Select(p => (string?)p.BrandName).ToList()),
            BuildRow("priceFrom", "Giá từ", ordered.Select(r => (string?)FormatVnd(r.Product.Variants.Min(v => r.PriceOf(v)))).ToList()),
            BuildRow("rating", "Đánh giá", products.Select(p => p.ReviewCount > 0 ? $"{p.Rating:0.0}/5 ({p.ReviewCount})" : null).ToList()),
            BuildRow("availability", "Tình trạng", products.Select(p => (string?)(p.InStock ? "Còn hàng" : "Hết hàng")).ToList())
        };

        // r.Specs đã được chuẩn hóa key (SpecCatalog), nên "Màn hình" của sản phẩm A và "screen" của sản phẩm B
        // nằm chung một dòng. Thông số thuộc danh mục chuẩn xếp trước theo thứ tự chuẩn, thông số lạ xếp sau.
        foreach (var key in OrderedSpecKeys(ordered).Where(k => k is not (SpecCatalog.Size or SpecCatalog.Weight)))
        {
            rowsOut.Add(BuildRow(key, SpecCatalog.LabelFor(key), ordered.Select(r => SpecText(r, key)).ToList()));
        }

        // Kích thước và trọng lượng luôn có dòng; chưa có số đo thì dùng thông số dạng chữ nếu có ("40 mm / 44 mm")
        rowsOut.Add(BuildRow("dimensions", "Kích thước (D × R × dày)", ordered
            .Zip(products, (r, p) => DimensionParser.FormatSize(p.Dimensions) ?? SpecText(r, SpecCatalog.Size)).ToList()));
        rowsOut.Add(BuildRow(SpecCatalog.Weight, SpecCatalog.LabelFor(SpecCatalog.Weight), ordered
            .Zip(products, (r, p) => DimensionParser.FormatWeight(p.Dimensions) ?? SpecText(r, SpecCatalog.Weight)).ToList()));

        var sameCategory = ordered.Select(r => r.Product.CategoryId).Distinct().Count() == 1;
        return Ok(new CompareResponse(products, rowsOut, sameCategory));
    }

    public static List<string> OrderedSpecKeys(IReadOnlyList<CatalogProductRow> rows)
    {
        var present = new List<string>();
        foreach (var row in rows)
        {
            foreach (var key in row.Specs.Keys)
            {
                if (!present.Contains(key, StringComparer.OrdinalIgnoreCase))
                {
                    present.Add(key);
                }
            }
        }

        var known = SpecCatalog.Definitions
            .Select(d => d.Key)
            .Where(k => present.Contains(k, StringComparer.OrdinalIgnoreCase));
        var unknown = present.Where(k => SpecCatalog.Find(k) is null);
        return known.Concat(unknown).ToList();
    }

    private static string? SpecText(CatalogProductRow row, string key) =>
        row.Specs.TryGetValue(key, out var value) ? NullIfBlank(SpecParser.ToText(value)) : null;

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static CompareRowDto BuildRow(string key, string label, List<string?> values)
    {
        var distinct = values
            .Select(v => TextNormalizer.Normalize(v))
            .Distinct()
            .Count();
        return new CompareRowDto(key, label, values, distinct > 1);
    }

    private static string FormatVnd(long amount) =>
        // 31990000 → "31.990.000 ₫" (không phụ thuộc cài đặt ngôn ngữ của server)
        amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.') + " ₫";

    private static ObjectResult InvalidIds() =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "COMPARE_INVALID_IDS",
            $"Chọn từ {MinItems} đến {MaxItems} sản phẩm để so sánh.");
}
