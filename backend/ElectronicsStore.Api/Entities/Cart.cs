namespace ElectronicsStore.Api.Entities;

/// <summary>Giỏ hàng, mỗi tài khoản có đúng một giỏ.</summary>
public class Cart
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    /// <summary>Tăng 1 mỗi khi nội dung giỏ thay đổi. API trả ra dạng "cart-{Version}" (cartVersion).</summary>
    public int Version { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public AppUser User { get; set; } = null!;
    public ICollection<CartItem> Items { get; set; } = [];
}
