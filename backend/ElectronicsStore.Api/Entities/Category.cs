namespace ElectronicsStore.Api.Entities;

/// <summary>Danh mục sản phẩm: Điện thoại, Laptop, Phụ kiện... Có thể có danh mục cha.</summary>
public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public int? ParentId { get; set; }
    public bool IsActive { get; set; } = true;

    public Category? Parent { get; set; }
    public ICollection<Category> Children { get; set; } = [];
    public ICollection<Product> Products { get; set; } = [];
}
