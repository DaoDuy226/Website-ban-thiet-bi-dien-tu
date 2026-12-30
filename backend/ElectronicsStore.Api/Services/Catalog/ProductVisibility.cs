using ElectronicsStore.Api.Entities;

namespace ElectronicsStore.Api.Services.Catalog;

public static class ProductVisibility
{
    /// <summary>
    /// Sản phẩm khách được thấy: đang bán, danh mục đang bật và còn ít nhất một biến thể đang bán.
    /// Cùng điều kiện với trang danh mục, để sản phẩm đã ẩn không lộ qua API khác.
    /// </summary>
    public static IQueryable<Product> VisibleToCustomers(this IQueryable<Product> products) =>
        products.Where(p => p.IsActive && p.Category.IsActive && p.Variants.Any(v => v.IsActive));
}
