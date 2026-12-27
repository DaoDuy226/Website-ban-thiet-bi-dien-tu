namespace ElectronicsStore.Api.Entities;

/// <summary>Sản phẩm trong danh sách yêu thích của một tài khoản. Mỗi sản phẩm chỉ một dòng.</summary>
public class WishlistItem
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public int ProductId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public AppUser User { get; set; } = null!;
    public Product Product { get; set; } = null!;
}
