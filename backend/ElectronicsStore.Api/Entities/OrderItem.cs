namespace ElectronicsStore.Api.Entities;

/// <summary>Một dòng trong đơn. Lưu lại tên và giá lúc mua, để sau này đổi giá sản phẩm thì đơn cũ không bị ảnh hưởng.</summary>
public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public int VariantId { get; set; }
    public int? FlashSaleItemId { get; set; }

    public string ProductName { get; set; } = string.Empty;
    public string VariantName { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public long UnitPrice { get; set; }
    public int Quantity { get; set; }
    public long LineTotal { get; set; }

    public Order Order { get; set; } = null!;
    public Product Product { get; set; } = null!;
    public ProductVariant Variant { get; set; } = null!;
    public FlashSaleItem? FlashSaleItem { get; set; }
}
