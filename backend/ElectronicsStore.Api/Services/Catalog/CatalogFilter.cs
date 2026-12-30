using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Entities;

namespace ElectronicsStore.Api.Services.Catalog;

/// <summary>
/// Bộ lọc của trang danh mục, viết lại theo đúng logic đang chạy với dữ liệu giả ở
/// frontend/src/services/catalogService.js để khi nối API thật kết quả không đổi.
/// </summary>
public sealed class CatalogFilter
{
    // Thông số trong CatalogProductRow.Specs đã được SpecCatalog đổi về key chuẩn,
    // nên chỉ cần tra một key (key tiếng Việt cũ như "Bộ nhớ trong", "Tần số quét" đã được map sẵn).
    private static readonly string[] RamKeys = [SpecCatalog.Ram];
    private static readonly string[] StorageKeys = [SpecCatalog.Storage];
    private static readonly string[] RefreshRateKeys = [SpecCatalog.RefreshRate];
    private static readonly string[] ConnectivityKeys = [SpecCatalog.Connectivity];

    private readonly string _query;
    private readonly string? _category;
    private readonly List<string> _brands;
    private readonly long _minPrice;
    private readonly long _maxPrice;
    private readonly List<string> _ram;
    private readonly List<string> _storage;
    private readonly List<string> _refreshRate;
    private readonly List<string> _connectivity;
    private readonly bool _inStock;

    public CatalogFilter(ProductQuery q)
    {
        _query = TextNormalizer.Normalize(q.Q);
        _category = string.IsNullOrWhiteSpace(q.Category) || q.Category == "all" ? null : q.Category.Trim();
        _brands = TextNormalizer.SplitCsv(q.Brands);
        _minPrice = q.MinPrice ?? 0;
        _maxPrice = q.MaxPrice ?? long.MaxValue;
        if (_maxPrice < _minPrice)
        {
            _maxPrice = _minPrice;
        }
        _ram = TextNormalizer.SplitCsv(q.Ram).Select(TextNormalizer.Compact).ToList();
        _storage = TextNormalizer.SplitCsv(q.Storage).Select(TextNormalizer.Compact).ToList();
        _refreshRate = TextNormalizer.SplitCsv(q.RefreshRate).Select(TextNormalizer.Compact).ToList();
        _connectivity = TextNormalizer.SplitCsv(q.Connectivity).Select(TextNormalizer.Compact).ToList();
        _inStock = q.InStock is "1" || string.Equals(q.InStock, "true", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Biến thể khớp bộ lọc giá, bộ nhớ, còn hàng.</summary>
    public List<ProductVariant> MatchingVariants(CatalogProductRow row) =>
        row.Product.Variants.Where(v => VariantMatches(row, v)).ToList();

    /// <summary>Sản phẩm có khớp bộ lọc không. ignoreCategory / ignoreBrands dùng để đếm facets.</summary>
    public bool Matches(CatalogProductRow row, bool ignoreCategory = false, bool ignoreBrands = false)
    {
        var p = row.Product;

        if (_query.Length > 0 && !Haystack(row).Contains(_query, StringComparison.Ordinal))
        {
            return false;
        }

        if (!ignoreCategory && _category is not null
            && p.Category.Slug != _category && p.Category.Parent?.Slug != _category)
        {
            return false;
        }

        if (!ignoreBrands && _brands.Count > 0 && !_brands.Contains(p.Brand.Slug, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!SpecMatches(row, RamKeys, _ram) || !SpecMatches(row, RefreshRateKeys, _refreshRate))
        {
            return false;
        }

        if (_connectivity.Count > 0)
        {
            // Thông số kết nối có thể là mảng ["5G","USB-C"] hoặc chuỗi "5G, USB-C": chỉ cần chứa một lựa chọn
            var supported = TextNormalizer.Compact(string.Join(",", SpecParser.Find(row.Specs, ConnectivityKeys)));
            if (!_connectivity.Any(option => supported.Contains(option, StringComparison.Ordinal)))
            {
                return false;
            }
        }

        return p.Variants.Any(v => VariantMatches(row, v));
    }

    private bool VariantMatches(CatalogProductRow row, ProductVariant v)
    {
        if (v.Price < _minPrice || v.Price > _maxPrice)
        {
            return false;
        }

        if (_inStock && v.StockQuantity <= 0)
        {
            return false;
        }

        if (_storage.Count > 0)
        {
            var storage = v.Storage ?? SpecParser.Find(row.Specs, StorageKeys).FirstOrDefault();
            var value = TextNormalizer.Compact(storage);
            if (value.Length == 0 || !_storage.Any(option => value.StartsWith(option, StringComparison.Ordinal)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>"8 GB" khớp "8 GB" và "8 GB (demo)" nhưng không khớp "18 GB".</summary>
    private static bool SpecMatches(CatalogProductRow row, string[] keys, List<string> options)
    {
        if (options.Count == 0)
        {
            return true;
        }

        var values = SpecParser.Find(row.Specs, keys).Select(TextNormalizer.Compact).ToList();
        return values.Any(value => options.Any(option => value.StartsWith(option, StringComparison.Ordinal)));
    }

    private static string Haystack(CatalogProductRow row)
    {
        var p = row.Product;
        var parts = new List<string?> { p.Name, p.Brand.Name, p.Category.Name, p.ShortDescription };
        parts.AddRange(row.Specs.Values.Select(SpecParser.ToText));
        parts.AddRange(p.Variants.Select(v => $"{v.Name} {v.Sku}"));
        return TextNormalizer.Normalize(string.Join(' ', parts.Where(x => !string.IsNullOrWhiteSpace(x))));
    }
}
