using System.ComponentModel.DataAnnotations;

namespace ElectronicsStore.Api.Dtos.Carts;

public record CartItemDto(
    int ItemId,
    int ProductId,
    int VariantId,
    string ProductName,
    string VariantName,
    string? ImageUrl,
    long UnitPrice,
    int Quantity,
    int AvailableQuantity,
    long LineTotal);

public record CartDto(
    string CartVersion,
    string Currency,
    IReadOnlyList<CartItemDto> Items,
    long TotalQuantity,
    long Subtotal);

public sealed class AddCartItemRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn biến thể sản phẩm.")]
    public int VariantId { get; set; }

    [Range(1, 1000, ErrorMessage = "Số lượng phải từ 1 đến 1000.")]
    public int Quantity { get; set; }
}

public sealed class UpdateCartItemRequest
{
    [Range(1, 1000, ErrorMessage = "Số lượng phải từ 1 đến 1000.")]
    public int Quantity { get; set; }
}

public static class CartVersion
{
    public static string Format(int version) => $"cart-{version}";
}
