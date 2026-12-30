using System.Text.RegularExpressions;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Entities;

namespace ElectronicsStore.Api.Services.Catalog;

/// <summary>
/// Bộ lọc của trang danh mục. Tên tham số khớp với frontend/src/services/catalogService.js.
/// Thông số trong CatalogProductRow.Specs đã được SpecCatalog đổi về key chuẩn.
/// </summary>
public sealed class CatalogFilter
{
    // Tên biến thể laptop có ghi RAM riêng: "16 GB RAM / 512 GB SSD"
    private static readonly Regex VariantRam = new(@"\d+\s*gb\s*ram\b", RegexOptions.CultureInvariant);

    private readonly string[] _keywords;
    private readonly string? _category;
    private readonly List<string> _brands;
    private readonly long _minPrice;
    private readonly long _maxPrice;
    private readonly SpecMatcher _ram;
    private readonly SpecMatcher _storage;
    private readonly SpecMatcher _refreshRate;
    private readonly SpecMatcher _connectivity;
    private readonly bool _inStock;

    public CatalogFilter(ProductQuery q)
    {
        _keywords = TextNormalizer.Normalize(q.Q).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        _category = string.IsNullOrWhiteSpace(q.Category) || q.Category == "all" ? null : q.Category.Trim();
        _brands = TextNormalizer.SplitCsv(q.Brands);
        _minPrice = q.MinPrice ?? 0;
        _maxPrice = q.MaxPrice ?? long.MaxValue;
        if (_maxPrice < _minPrice)
        {
            _maxPrice = _minPrice;
        }
        _ram = new SpecMatcher(q.Ram);
        _storage = new SpecMatcher(q.Storage);
        _refreshRate = new SpecMatcher(q.RefreshRate);
        _connectivity = new SpecMatcher(q.Connectivity);
        _inStock = q.InStock is "1" || string.Equals(q.InStock, "true", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Biến thể khớp bộ lọc giá, RAM, bộ nhớ, còn hàng.</summary>
    public List<ProductVariant> MatchingVariants(CatalogProductRow row) =>
        row.Product.Variants.Where(v => VariantMatches(row, v)).ToList();

    /// <summary>Sản phẩm có khớp bộ lọc không. ignoreCategory / ignoreBrands dùng để đếm facets.</summary>
    public bool Matches(CatalogProductRow row, bool ignoreCategory = false, bool ignoreBrands = false)
    {
        var p = row.Product;

        // Mọi từ khóa phải có mặt, không cần liền nhau: "samsung s25" tìm được "Samsung Galaxy S25"
        if (_keywords.Length > 0)
        {
            var haystack = Haystack(row);
            if (!_keywords.All(keyword => haystack.Contains(keyword, StringComparison.Ordinal)))
            {
                return false;
            }
        }

        if (!ignoreCategory && _category is not null
            && !string.Equals(p.Category.Slug, _category, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(p.Category.Parent?.Slug, _category, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!ignoreBrands && _brands.Count > 0 && !_brands.Contains(p.Brand.Slug, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        // Thông số có thể là mảng ["5G","USB-C"] hoặc chuỗi "5G, USB-C": chỉ cần chứa một lựa chọn
        if ((_refreshRate.IsActive && !_refreshRate.Matches(SpecText(row, SpecCatalog.RefreshRate)))
            || (_connectivity.IsActive && !_connectivity.Matches(SpecText(row, SpecCatalog.Connectivity))))
        {
            return false;
        }

        return p.Variants.Any(v => VariantMatches(row, v));
    }

    private bool VariantMatches(CatalogProductRow row, ProductVariant v)
    {
        var price = row.PriceOf(v);   // khách thấy giá flash sale nên lọc cũng theo giá đó
        if (price < _minPrice || price > _maxPrice)
        {
            return false;
        }

        if (_inStock && v.StockQuantity <= 0)
        {
            return false;
        }

        if (_ram.IsActive)
        {
            // Biến thể có ghi RAM thì so theo biến thể, không thì theo thông số chung của sản phẩm
            var variantRam = VariantRam.Match(TextNormalizer.Normalize(v.Name));
            if (!_ram.Matches(variantRam.Success ? variantRam.Value : SpecText(row, SpecCatalog.Ram)))
            {
                return false;
            }
        }

        if (_storage.IsActive
            && !_storage.Matches(string.IsNullOrWhiteSpace(v.Storage) ? SpecText(row, SpecCatalog.Storage) : v.Storage))
        {
            return false;
        }

        return true;
    }

    private static string SpecText(CatalogProductRow row, string key) =>
        string.Join(", ", SpecParser.Find(row.Specs, key));

    private static string Haystack(CatalogProductRow row)
    {
        var p = row.Product;
        var parts = new List<string?> { p.Name, p.Brand.Name, p.Category.Name, p.ShortDescription };
        parts.AddRange(row.Specs.Values.Select(SpecParser.ToText));
        parts.AddRange(p.Variants.Select(v => $"{v.Name} {v.Sku}"));
        return TextNormalizer.Normalize(string.Join(' ', parts.Where(x => !string.IsNullOrWhiteSpace(x))));
    }
}
