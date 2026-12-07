namespace ElectronicsStore.Api.Entities;

/// <summary>Một dòng trong giỏ. Mỗi biến thể chỉ có một dòng, thêm lại thì cộng số lượng.</summary>
public class CartItem
{
    public int Id { get; set; }
    public int CartId { get; set; }
    public int VariantId { get; set; }
    public int Quantity { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    public Cart Cart { get; set; } = null!;
    public ProductVariant Variant { get; set; } = null!;
}
