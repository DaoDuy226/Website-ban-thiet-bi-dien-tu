using Microsoft.Data.SqlClient;

namespace ElectronicsStore.Api.Data;

/// <summary>
/// Nhận biết lỗi ghi DB theo đúng tên ràng buộc, để chỉ đổi lỗi đúng loại sang 400/404/409.
/// Lỗi khác (mất kết nối, timeout, ràng buộc lạ...) vẫn là lỗi 500, không bị báo nhầm thành "đã tồn tại".
/// </summary>
public static class DbErrors
{
    public const string ProductSlug = "IX_Products_Slug";
    public const string VariantSku = "IX_ProductVariants_Sku";
    public const string BrandSlug = "IX_Brands_Slug";
    public const string CategorySlug = "IX_Categories_Slug";
    public const string ReviewUnique = "IX_Reviews_ProductId_UserId";
    public const string WishlistUnique = "IX_WishlistItems_UserId_ProductId";

    public const string ProductCategory = "FK_Products_Categories_CategoryId";
    public const string ProductBrand = "FK_Products_Brands_BrandId";
    public const string CategoryParent = "FK_Categories_Categories_ParentId";
    public const string VariantProduct = "FK_ProductVariants_Products_ProductId";
    public const string ReviewProduct = "FK_Reviews_Products_ProductId";
    public const string WishlistProduct = "FK_WishlistItems_Products_ProductId";
    public const string FlashSaleItemVariant = "FK_FlashSaleItems_ProductVariants_ProductVariantId";
    public const string OrderItemProduct = "FK_OrderItems_Products_ProductId";
    public const string OrderItemVariant = "FK_OrderItems_ProductVariants_VariantId";
    public const string OrderItemFlashSaleItem = "FK_OrderItems_FlashSaleItems_FlashSaleItemId";

    /// <summary>
    /// Lỗi có phải do vi phạm một trong các ràng buộc này không.
    /// Dùng được cho cả DbUpdateException (SaveChanges) và SqlException (ExecuteDelete, ExecuteUpdate).
    /// </summary>
    public static bool Violates(Exception exception, params string[] constraints)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql)
            {
                return IsConstraintError(sql.Number, sql.Message, constraints);
            }
        }
        return false;
    }

    /// <summary>2601, 2627: trùng chỉ mục duy nhất. 547: vi phạm khóa ngoại hoặc CHECK.</summary>
    internal static bool IsConstraintError(int number, string message, params string[] constraints) =>
        number is 2601 or 2627 or 547
        && constraints.Any(name => message.Contains(name, StringComparison.OrdinalIgnoreCase));
}
