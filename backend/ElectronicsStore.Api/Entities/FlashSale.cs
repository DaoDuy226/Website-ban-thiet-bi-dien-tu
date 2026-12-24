namespace ElectronicsStore.Api.Entities;

/// <summary>
/// Một đợt flash sale: trong khoảng StartsAt–EndsAt (giờ UTC), các biến thể trong Items được bán giá SalePrice
/// cho tới khi hết Quantity suất. Tắt IsActive để tạm dừng đợt mà không xóa.
/// </summary>
public class FlashSale
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public List<FlashSaleItem> Items { get; set; } = [];
}

/// <summary>Một biến thể tham gia flash sale, với giá sale và số suất.</summary>
public class FlashSaleItem
{
    public int Id { get; set; }
    public int FlashSaleId { get; set; }
    public int ProductVariantId { get; set; }
    public long SalePrice { get; set; }
    /// <summary>Tổng số suất giá sale của đợt.</summary>
    public int Quantity { get; set; }
    /// <summary>Số suất đã bán. Tăng khi đặt đơn, giảm khi hủy đơn (phần giỏ hàng / đơn hàng của Nguyên).</summary>
    public int SoldCount { get; set; }

    public FlashSale FlashSale { get; set; } = null!;
    public ProductVariant ProductVariant { get; set; } = null!;
}
