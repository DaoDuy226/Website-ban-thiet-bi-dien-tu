using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Carts;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Marketing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

[ApiController]
[Route("api/cart")]
[Authorize(Roles = AppRoles.Customer)]
[Produces("application/json")]
public sealed class CartController(AppDbContext db) : ControllerBase
{
    private string UserId => User.GetUserId()!;

    [HttpGet]
    [ProducesResponseType<CartDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CartDto>> Get(CancellationToken ct)
    {
        try
        {
            return Ok(await BuildSnapshotAsync(ct));
        }
        catch (OverflowException)
        {
            return CartAmountOverflow();
        }
    }

    [HttpPost("items")]
    [ProducesResponseType<CartDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddItem(AddCartItemRequest request, CancellationToken ct)
    {
        var variant = await db.ProductVariants
            .AsNoTracking()
            .Where(v => v.Id == request.VariantId && v.IsActive && v.Product.IsActive && v.Product.Category.IsActive)
            .Select(v => new { v.Id, v.StockQuantity })
            .FirstOrDefaultAsync(ct);

        if (variant is null)
        {
            return ApiProblem.Create(StatusCodes.Status404NotFound, "VARIANT_NOT_FOUND",
                "Sản phẩm này không còn được bán.");
        }

        var cart = await db.Carts.FirstOrDefaultAsync(c => c.UserId == UserId, ct);
        CartItem? existing = null;
        if (cart is null)
        {
            cart = new Cart { UserId = UserId };
            db.Carts.Add(cart);
        }
        else
        {
            existing = await db.CartItems.FirstOrDefaultAsync(
                i => i.CartId == cart.Id && i.VariantId == variant.Id, ct);
        }

        var currentTotalQuantity = cart.Id == 0
            ? 0L
            : await db.CartItems.Where(item => item.CartId == cart.Id)
                .SumAsync(item => (long)item.Quantity, ct);
        var newQuantity = (long)(existing?.Quantity ?? 0) + request.Quantity;
        var projectedTotalQuantity = checked(currentTotalQuantity + request.Quantity);
        if (projectedTotalQuantity > int.MaxValue)
        {
            return CartQuantityLimitExceeded();
        }
        if (newQuantity > variant.StockQuantity)
        {
            return InsufficientStock(variant.Id, variant.StockQuantity);
        }

        if (existing is null)
        {
            cart.Items.Add(new CartItem { VariantId = variant.Id, Quantity = (int)newQuantity });
        }
        else
        {
            existing.Quantity = (int)newQuantity;
        }

        Touch(cart);
        return await SaveAndReturnSnapshotAsync(ct);
    }

    [HttpPatch("items/{itemId:int}")]
    [ProducesResponseType<CartDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateItem(
        int itemId,
        UpdateCartItemRequest request,
        CancellationToken ct)
    {
        var item = await FindItemAsync(itemId, ct);
        if (item is null)
        {
            return CartItemNotFound();
        }

        var variant = item.Variant;
        var available = variant.IsActive && variant.Product.IsActive && variant.Product.Category.IsActive
            ? variant.StockQuantity
            : 0;
        if (request.Quantity > available)
        {
            return InsufficientStock(variant.Id, available);
        }

        item.Quantity = request.Quantity;
        Touch(item.Cart);
        return await SaveAndReturnSnapshotAsync(ct);
    }

    [HttpDelete("items/{itemId:int}")]
    [ProducesResponseType<CartDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RemoveItem(int itemId, CancellationToken ct)
    {
        var item = await FindItemAsync(itemId, ct);
        if (item is null)
        {
            return CartItemNotFound();
        }

        db.CartItems.Remove(item);
        Touch(item.Cart);
        return await SaveAndReturnSnapshotAsync(ct);
    }

    private Task<CartItem?> FindItemAsync(int itemId, CancellationToken ct) =>
        db.CartItems
            .Include(i => i.Cart)
            .Include(i => i.Variant).ThenInclude(v => v.Product).ThenInclude(p => p.Category)
            .FirstOrDefaultAsync(i => i.Id == itemId && i.Cart.UserId == UserId, ct);

    private async Task<IActionResult> SaveAndReturnSnapshotAsync(CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await db.SaveChangesAsync(ct);
            var snapshot = await BuildSnapshotAsync(ct);
            await transaction.CommitAsync(ct);
            return Ok(snapshot);
        }
        catch (DbUpdateConcurrencyException)
        {
            return CartChanged();
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Concurrent requests can race while creating a cart or a variant row.
            return CartChanged();
        }

        catch (OverflowException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return CartAmountOverflow();
        }
    }

    private async Task<CartDto> BuildSnapshotAsync(CancellationToken ct)
    {
        var cart = await db.Carts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserId == UserId, ct);
        if (cart is null)
        {
            return new CartDto(CartVersion.Format(0), "VND", [], 0, 0);
        }

        var rows = await db.CartItems.AsNoTracking()
            .Where(i => i.CartId == cart.Id)
            .OrderBy(i => i.Id)
            .Select(i => new
            {
                i.Id,
                i.Quantity,
                VariantId = i.Variant.Id,
                ProductId = i.Variant.ProductId,
                ProductName = i.Variant.Product.Name,
                VariantName = i.Variant.Name,
                ImageUrl = i.Variant.ImageUrl ?? i.Variant.Product.ThumbnailUrl,
                i.Variant.Price,
                StockQuantity = i.Variant.StockQuantity,
                IsSellable = i.Variant.IsActive && i.Variant.Product.IsActive && i.Variant.Product.Category.IsActive
            })
            .ToListAsync(ct);

        var flashSalePrices = await FlashSalePricing.LoadActivePricesAsync(
            db, rows.ToDictionary(row => row.VariantId, row => row.Quantity), DateTime.UtcNow, ct);

        var items = rows.Select(row =>
        {
            var unitPrice = flashSalePrices.TryGetValue(row.VariantId, out var flashSalePrice)
                ? flashSalePrice.SalePrice
                : row.Price;
            return new CartItemDto(
            row.Id,
            row.ProductId,
            row.VariantId,
            row.ProductName,
            row.VariantName,
            Request.ToAbsoluteUrl(row.ImageUrl),
            unitPrice,
            row.Quantity,
            row.IsSellable ? row.StockQuantity : 0,
            checked(unitPrice * row.Quantity));
        })
            .ToList();

        return new CartDto(
            CartVersion.Format(cart.Version),
            "VND",
            items,
            items.Aggregate(0L, (total, item) => checked(total + item.Quantity)),
            items.Aggregate(0L, (total, item) => checked(total + item.LineTotal)));
    }

    private static void Touch(Cart cart)
    {
        cart.Version++;
        cart.UpdatedAt = DateTime.UtcNow;
    }

    private static ObjectResult CartItemNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "CART_ITEM_NOT_FOUND",
            "Sản phẩm này không còn trong giỏ hàng.");

    private static ObjectResult CartChanged() =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "CART_CHANGED",
            "Giỏ hàng vừa thay đổi. Vui lòng tải lại giỏ hàng.");

    private static ObjectResult InsufficientStock(int variantId, int availableQuantity)
    {
        var message = availableQuantity > 0
            ? $"Biến thể này chỉ còn {availableQuantity} sản phẩm."
            : "Sản phẩm này đã hết hàng hoặc không còn được bán.";
        var result = ApiProblem.Create(StatusCodes.Status409Conflict,
            "INSUFFICIENT_STOCK", message);

        if (result.Value is ProblemDetails problem)
        {
            problem.Extensions["variantId"] = variantId;
            problem.Extensions["availableQuantity"] = availableQuantity;
        }

        return result;
    }

    private static ObjectResult CartAmountOverflow() =>
        ApiProblem.Create(StatusCodes.Status422UnprocessableEntity, "CART_AMOUNT_INVALID",
            "Tổng tiền giỏ hàng vượt giới hạn được hỗ trợ.");

    private static ObjectResult CartQuantityLimitExceeded() =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR",
            "Tổng số lượng sản phẩm trong giỏ hàng vượt giới hạn được hỗ trợ.");

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
