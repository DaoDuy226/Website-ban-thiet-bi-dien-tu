using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Services.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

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
                p.Variants.Select(v => v.ToDto(Request, r.FlashFor(v))).ToList());
        }).ToList();

        // 4. Các dòng so sánh: vài dòng cố định, rồi mọi thông số theo thứ tự xuất hiện
        var rowsOut = new List<CompareRowDto>
        {
            BuildRow("Thương hiệu", products.Select(p => (string?)p.BrandName).ToList()),
            BuildRow("Giá từ", products.Select(p => (string?)FormatVnd(p.MinPrice)).ToList()),
            BuildRow("Đánh giá", products.Select(p => p.ReviewCount > 0 ? $"{p.Rating:0.0}/5 ({p.ReviewCount})" : null).ToList()),
            BuildRow("Tình trạng", products.Select(p => (string?)(p.InStock ? "Còn hàng" : "Hết hàng")).ToList())
        };

        var specKeys = new List<string>();
        foreach (var row in ordered)
        {
            foreach (var key in row.Specs.Keys)
            {
                if (!specKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
                {
                    specKeys.Add(key);
                }
            }
        }

        foreach (var key in specKeys)
        {
            var values = ordered
                .Select(r => r.Specs.TryGetValue(key, out var value) ? SpecParser.ToText(value) : null)
                .ToList();
            rowsOut.Add(BuildRow(key, values));
        }

        var sameCategory = ordered.Select(r => r.Product.CategoryId).Distinct().Count() == 1;
        return Ok(new CompareResponse(products, rowsOut, sameCategory));
    }

    private static CompareRowDto BuildRow(string key, List<string?> values)
    {
        var distinct = values
            .Select(v => TextNormalizer.Normalize(v))
            .Distinct()
            .Count();
        return new CompareRowDto(key, values, distinct > 1);
    }

    private static string FormatVnd(long amount) =>
        // 31990000 → "31.990.000 ₫" (không phụ thuộc cài đặt ngôn ngữ của server)
        amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.') + " ₫";

    private static ObjectResult InvalidIds() =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "COMPARE_INVALID_IDS",
            $"Chọn từ {MinItems} đến {MaxItems} sản phẩm để so sánh.");
}
