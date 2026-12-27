namespace ElectronicsStore.Api.Entities;

/// <summary>Biến thể cụ thể của sản phẩm (màu, cấu hình), ví dụ "Đen · 128 GB". Giỏ hàng và đơn hàng tham chiếu tới biến thể.</summary>
public class ProductVariant
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    /// <summary>Tên hiển thị, ví dụ "Đen · 128 GB".</summary>
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string? Color { get; set; }
    public string? Storage { get; set; }
    /// <summary>Giá bán, số nguyên VND.</summary>
    public long Price { get; set; }
    /// <summary>Giá gốc trước giảm (để gạch ngang trên giao diện), có thể null.</summary>
    public long? OriginalPrice { get; set; }
    public int StockQuantity { get; set; }
    public string? ImageUrl { get; set; }
    public bool IsActive { get; set; } = true;

    public Product Product { get; set; } = null!;
}
