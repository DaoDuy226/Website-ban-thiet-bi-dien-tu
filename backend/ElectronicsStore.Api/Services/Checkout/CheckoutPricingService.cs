using ElectronicsStore.Api.Dtos.Carts;
using ElectronicsStore.Api.Dtos.Orders;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Services.Marketing;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Services.Checkout;

public sealed class CheckoutPricingService(AppDbContext db)
{
    public async Task<CheckoutPreviewResponse> PreviewAsync(
        string userId,
        string cartVersion,
        string? couponCode,
        CancellationToken ct,
        int? walletClaimId = null)
    {
        var cart = await db.Carts.AsNoTracking()
            .Include(c => c.Items)
                .ThenInclude(i => i.Variant)
                    .ThenInclude(v => v.Product)
                        .ThenInclude(p => p.Category)
            .FirstOrDefaultAsync(c => c.UserId == userId, ct);

        var currentVersion = CartVersion.Format(cart?.Version ?? 0);
        if (!string.Equals(cartVersion, currentVersion, StringComparison.Ordinal))
        {
            throw new CheckoutPricingException(
                StatusCodes.Status409Conflict, "CART_CHANGED",
                "Giỏ hàng đã thay đổi. Vui lòng tải lại giỏ hàng.");
        }

        if (cart is null || cart.Items.Count == 0)
        {
            throw new CheckoutPricingException(
                StatusCodes.Status409Conflict, "CART_EMPTY", "Giỏ hàng đang trống.");
        }

        foreach (var item in cart.Items)
        {
            if (!item.Variant.IsActive || !item.Variant.Product.IsActive || !item.Variant.Product.Category.IsActive)
            {
                throw new CheckoutPricingException(
                    StatusCodes.Status409Conflict, "PRODUCT_UNAVAILABLE",
                    "Một sản phẩm trong giỏ không còn được kinh doanh.", item.VariantId);
            }

            if (item.Quantity > item.Variant.StockQuantity)
            {
                throw new CheckoutPricingException(
                    StatusCodes.Status409Conflict, "INSUFFICIENT_STOCK",
                    "Tồn kho hiện tại không đủ cho số lượng trong giỏ.",
                    item.VariantId, item.Variant.StockQuantity);
            }
        }

        var nowUtc = DateTime.UtcNow;
        var flashSalePrices = await FlashSalePricing.LoadActivePricesAsync(
            db, cart.Items.ToDictionary(i => i.VariantId, i => i.Quantity), nowUtc, ct);
        var subtotal = CalculateSubtotal(cart.Items.Select(i =>
        {
            var unitPrice = flashSalePrices.TryGetValue(i.VariantId, out var flashSalePrice)
                ? flashSalePrice.SalePrice
                : i.Variant.Price;
            return (unitPrice, i.Quantity);
        }));
        var quote = await CalculateAsync(subtotal, couponCode, nowUtc, ct, userId, walletClaimId);
        return new CheckoutPreviewResponse(
            currentVersion, "VND", quote.CouponCode, quote.Subtotal,
            quote.DiscountAmount, quote.ShippingFee, quote.TotalAmount,
            quote.WalletClaimId, quote.FreeShippingReason);
    }

    public async Task<CheckoutQuote> CalculateAsync(
        long subtotal,
        string? couponCode,
        DateTime nowUtc,
        CancellationToken ct,
        string? userId = null,
        int? walletClaimId = null)
    {
        if (subtotal < 0)
        {
            throw InvalidAmount();
        }

        var freeShippingReason = userId is not null && LoyaltyService.GetTier(
            await LoyaltyService.GetDeliveredSpendingAsync(db, userId, ct)).FreeShipping ? "LOYALTY_TIER" : null;
        var normalizedCode = NormalizeCouponCode(couponCode);
        if (normalizedCode is null)
        {
            if (walletClaimId is not null) throw CouponUnavailable();
            return BuildQuote(subtotal, null, 0, freeShippingReason);
        }

        var coupon = await db.Coupons.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Code.Trim().ToUpper() == normalizedCode, ct);

        if (coupon is null
            || !coupon.IsActive
            || nowUtc < coupon.StartsAt
            || nowUtc >= coupon.EndsAt
            || (coupon.UsageLimit is not null && coupon.UsedCount >= coupon.UsageLimit.Value)
            || coupon.UsedCount < 0
            || coupon.MinOrderAmount < 0
            || subtotal < coupon.MinOrderAmount)
        {
            throw CouponUnavailable();
        }

        if (walletClaimId is not null && !await UsableWalletClaim(walletClaimId.Value, userId, coupon.Id, nowUtc).AnyAsync(ct))
        {
            throw CouponUnavailable();
        }
        if (walletClaimId is null && userId is not null)
        {
            // Typing a code the customer has in their wallet follows the same redemption rules as selecting it.
            var claim = await db.UserClaimedCoupons
                .Where(entry => entry.UserId == userId && entry.CouponId == coupon.Id)
                .OrderByDescending(entry => !entry.IsUsed && entry.ExpiresAt > nowUtc)
                .ThenBy(entry => entry.ClaimedAt).ThenBy(entry => entry.Id)
                .Select(entry => new { entry.Id, entry.IsUsed, entry.ExpiresAt }).FirstOrDefaultAsync(ct);
            if (claim is not null)
            {
                if (claim.IsUsed || claim.ExpiresAt <= nowUtc) throw CouponUnavailable();
                walletClaimId = claim.Id;
            }
            else if (await db.SpinWheelPrizes.AnyAsync(prize => prize.CouponId == coupon.Id, ct))
            {
                // Mã của vòng quay chỉ dành cho người đã quay trúng.
                throw CouponUnavailable();
            }
        }

        long discount;
        switch (coupon.DiscountType)
        {
            case DiscountType.FixedAmount when coupon.DiscountValue > 0:
                discount = Math.Min(coupon.DiscountValue, subtotal);
                break;
            case DiscountType.Percent when coupon.DiscountValue is >= 1 and <= 100:
                discount = checked((long)decimal.Floor((decimal)subtotal * coupon.DiscountValue / 100m));
                if (coupon.MaxDiscountAmount is < 0)
                {
                    throw CouponUnavailable();
                }
                if (coupon.MaxDiscountAmount is long maximum)
                {
                    discount = Math.Min(discount, maximum);
                }
                break;
            default:
                throw CouponUnavailable();
        }

        discount = Math.Min(discount, subtotal);
        return BuildQuote(subtotal, coupon, discount, freeShippingReason, walletClaimId);
    }

    public async Task<bool> TryConsumeAsync(CheckoutQuote quote, DateTime nowUtc, CancellationToken ct, string? userId = null)
    {
        var expected = quote.Coupon;
        if (expected is null)
        {
            return true;
        }

        var affected = await db.Coupons
            .Where(c => c.Id == expected.Id
                && c.Code == expected.Code
                && c.IsActive
                && c.StartsAt == expected.StartsAt
                && c.StartsAt <= nowUtc
                && c.EndsAt == expected.EndsAt
                && c.EndsAt > nowUtc
                && c.DiscountType == expected.DiscountType
                && c.DiscountValue == expected.DiscountValue
                && c.MaxDiscountAmount == expected.MaxDiscountAmount
                && c.MinOrderAmount == expected.MinOrderAmount
                && c.UsageLimit == expected.UsageLimit
                && c.UsedCount >= 0
                && c.UsedCount < int.MaxValue
                && (c.UsageLimit == null || c.UsedCount < c.UsageLimit.Value))
            .ExecuteUpdateAsync(update => update.SetProperty(c => c.UsedCount, c => c.UsedCount + 1), ct);

        if (affected != 1) return false;
        return quote.WalletClaimId is not int claimId
            || await UsableWalletClaim(claimId, userId, expected.Id, nowUtc)
                .ExecuteUpdateAsync(update => update.SetProperty(claim => claim.IsUsed, true), ct) == 1;
    }

    private IQueryable<UserClaimedCoupon> UsableWalletClaim(int id, string? userId, int couponId, DateTime nowUtc) =>
        db.UserClaimedCoupons.Where(claim => claim.Id == id && claim.UserId == userId
            && claim.CouponId == couponId && !claim.IsUsed && claim.ExpiresAt > nowUtc);

    public static string? NormalizeCouponCode(string? couponCode) =>
        string.IsNullOrWhiteSpace(couponCode) ? null : couponCode.Trim().ToUpperInvariant();

    public static long CalculateSubtotal(IEnumerable<(long UnitPrice, int Quantity)> lines)
    {
        long subtotal = 0;
        foreach (var (unitPrice, quantity) in lines)
        {
            if (unitPrice < 0 || quantity < 1)
            {
                throw InvalidAmount();
            }

            subtotal = checked(subtotal + checked(unitPrice * quantity));
        }

        return subtotal;
    }

    private static CheckoutQuote BuildQuote(long subtotal, Coupon? coupon, long discountAmount,
        string? freeShippingReason, int? walletClaimId = null)
    {
        const long shippingFee = 0;
        var total = checked(checked(subtotal - discountAmount) + shippingFee);
        return new CheckoutQuote(coupon, coupon is null ? null : NormalizeCouponCode(coupon.Code),
            subtotal, discountAmount, shippingFee, total, walletClaimId, freeShippingReason);
    }

    public static CheckoutPricingException CouponUnavailable() =>
        new(StatusCodes.Status409Conflict, "COUPON_UNAVAILABLE",
            "Mã giảm giá không hợp lệ hoặc hiện không còn khả dụng.");

    public static CheckoutPricingException InvalidAmount() =>
        new(StatusCodes.Status422UnprocessableEntity, "ORDER_AMOUNT_INVALID",
            "Tổng tiền đơn hàng vượt giới hạn được hỗ trợ.");
}

public sealed record CheckoutQuote(
    Coupon? Coupon,
    string? CouponCode,
    long Subtotal,
    long DiscountAmount,
    long ShippingFee,
    long TotalAmount,
    int? WalletClaimId = null,
    string? FreeShippingReason = null);

public sealed class CheckoutPricingException(
    int statusCode,
    string code,
    string message,
    int? variantId = null,
    int? availableQuantity = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
    public int? VariantId { get; } = variantId;
    public int? AvailableQuantity { get; } = availableQuantity;
}
