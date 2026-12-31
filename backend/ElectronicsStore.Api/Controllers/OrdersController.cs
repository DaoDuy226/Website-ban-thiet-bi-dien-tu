using System.Globalization;
using System.Net;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Carts;
using ElectronicsStore.Api.Dtos.Orders;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Checkout;
using ElectronicsStore.Api.Services.Marketing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ElectronicsStore.Api.Services.Payments;
using ElectronicsStore.Api.Services.Orders;

namespace ElectronicsStore.Api.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize(Roles = AppRoles.Customer)]
[Produces("application/json")]
public sealed class OrdersController(
    AppDbContext db,
    ILogger<OrdersController> logger,
    VnPayService vnPay,
    CheckoutPricingService pricing,
    OrderLifecycleService orderLifecycle,
    IOptions<VnPayOptions> vnPayOptions,
    VnPayOptionsValidator vnPayOptionsValidator) : ControllerBase
{
    private const long MaxVnPayAmount = 999_999_999_999L;
    private static readonly TimeSpan VnPayPaymentTtl = TimeSpan.FromMinutes(15);
    private string UserId => User.GetUserId()!;

    [HttpGet]
    [ProducesResponseType<OrderHistoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<OrderHistoryResponse>> GetHistory(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
        {
            const string message = "page phải từ 1 trở lên; pageSize phải từ 1 đến 100 và offset không được vượt giới hạn.";
            var errors = new Dictionary<string, string[]>();
            if (page < 1 || (long)(page - 1) * pageSize > int.MaxValue)
                errors["page"] = [message];
            if (pageSize is < 1 or > 100)
                errors["pageSize"] = [message];
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message, errors);
        }

        var orders = db.Orders.AsNoTracking().Where(o => o.UserId == UserId);
        var totalCount = await orders.CountAsync(ct);
        var rows = await orders
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new
            {
                o.Id,
                o.OrderNumber,
                o.CreatedAt,
                o.OrderStatus,
                o.PaymentMethod,
                o.PaymentStatus,
                o.TotalAmount,
                ItemCount = o.Items.Count
            })
            .ToListAsync(ct);
        var items = rows.Select(o => new OrderSummaryResponse(
            o.Id, o.OrderNumber, DateTime.SpecifyKind(o.CreatedAt, DateTimeKind.Utc),
            StatusText(o.OrderStatus), PaymentMethodText(o.PaymentMethod), StatusText(o.PaymentStatus),
            o.TotalAmount, "VND", o.ItemCount)).ToList();

        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return Ok(new OrderHistoryResponse(page, pageSize, totalCount, totalPages, items));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderResponse>> GetDetail(int id, CancellationToken ct)
    {
        var order = await db.Orders
            .AsNoTracking()
            .Include(o => o.Items.OrderBy(i => i.Id))
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == id && o.UserId == UserId, ct);

        if (order is null)
        {
            return ApiProblem.Create(StatusCodes.Status404NotFound,
                "ORDER_NOT_FOUND", "Không tìm thấy đơn hàng.");
        }

        return Ok(ToResponse(order));
    }

    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelCodOrder(int id, CancellationToken ct)
    {
        OrderCancellationResult result;
        try
        {
            result = await orderLifecycle.CancelCodOrderAsync(id, UserId, ct);
        }
        catch (OrderResourceReleaseException exception)
        {
            logger.LogError(exception, "Could not atomically release resources while cancelling COD order {OrderId}.", id);
            return ApiProblem.Create(StatusCodes.Status409Conflict, "ORDER_RESOURCE_RELEASE_FAILED",
                "The order could not be cancelled safely. Please contact support.");
        }

        if (result == OrderCancellationResult.NotFound)
            return ApiProblem.Create(StatusCodes.Status404NotFound, "ORDER_NOT_FOUND", "Không tìm thấy đơn hàng.");
        if (result == OrderCancellationResult.NotEligible)
            return ApiProblem.Create(StatusCodes.Status409Conflict, "ORDER_CANNOT_BE_CANCELLED",
                "Đơn hàng COD chỉ có thể hủy khi đang chờ xác nhận và chưa thanh toán.");

        var order = await db.Orders.AsNoTracking()
            .Include(item => item.Items.OrderBy(orderItem => orderItem.Id))
            .Include(item => item.Payments)
            .SingleOrDefaultAsync(item => item.Id == id && item.UserId == UserId, ct);
        return order is null
            ? ApiProblem.Create(StatusCodes.Status404NotFound, "ORDER_NOT_FOUND", "Không tìm thấy đơn hàng.")
            : Ok(ToResponse(order));
    }

    [HttpPost]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        CreateOrderRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        if (request is null)
        {
            return InvalidCheckoutRequest("body", "Request body không được để trống.");
        }
        if (request.ShippingAddress is null)
        {
            return InvalidCheckoutRequest("shippingAddress", "Thông tin nhận hàng không được để trống.");
        }
        if (request.Items is null || request.Items.Count == 0)
        {
            return InvalidCheckoutRequest("items", "Danh sách sản phẩm không được để trống.");
        }
        if (request.Items.Any(item => item is null))
        {
            return InvalidCheckoutRequest("items", "Danh sách sản phẩm không được chứa phần tử rỗng.");
        }

        if (!request.TryGetPaymentMethod(out var paymentMethod))
        {
            return InvalidCheckoutRequest("paymentMethod", "Only cod and vnpay payment methods are supported.");
        }
        if (paymentMethod == PaymentMethod.VnPay && !IsVnPayConfigured())
        {
            return ApiProblem.Create(StatusCodes.Status503ServiceUnavailable,
                "VNPAY_NOT_CONFIGURED", "VNPay is not configured for this environment.");
        }

        var key = idempotencyKey?.Trim();
        if (string.IsNullOrEmpty(key) || key.Length > 64)
        {
            const string message = "Cần gửi Idempotency-Key có độ dài từ 1 đến 64 ký tự.";
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
                new Dictionary<string, string[]> { ["idempotencyKey"] = [message] });
        }

        var recipientName = request.ShippingAddress.RecipientName.Trim();
        var phone = request.ShippingAddress.Phone.Trim();
        var addressLine = request.ShippingAddress.AddressLine.Trim();
        var shippingErrors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(recipientName))
            shippingErrors["shippingAddress.recipientName"] = ["RecipientName must not be empty."];
        if (string.IsNullOrWhiteSpace(phone))
            shippingErrors["shippingAddress.phone"] = ["Phone must not be empty."];
        if (string.IsNullOrWhiteSpace(addressLine))
            shippingErrors["shippingAddress.addressLine"] = ["AddressLine must not be empty."];
        if (shippingErrors.Count > 0)
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR",
                "Shipping fields must not be empty.", shippingErrors);

        var cartVersion = request.CartVersion?.Trim();
        var couponCode = CheckoutPricingService.NormalizeCouponCode(request.CouponCode);
        if (couponCode is { Length: > 50 })
        {
            const string message = "couponCode không được dài quá 50 ký tự.";
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
                new Dictionary<string, string[]> { ["couponCode"] = [message] });
        }

        if (string.IsNullOrWhiteSpace(cartVersion) || !request.ExpectedTotalAmount.HasValue)
        {
            const string message = "cartVersion và expectedTotalAmount phải được gửi cùng nhau cho checkout có precondition.";
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
                new Dictionary<string, string[]>
                {
                    ["cartVersion"] = [message],
                    ["expectedTotalAmount"] = [message]
                });
        }
        if (request.ExpectedTotalAmount is long expectedTotal && expectedTotal < 0)
        {
            const string message = "expectedTotalAmount không được âm.";
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
                new Dictionary<string, string[]> { ["expectedTotalAmount"] = [message] });
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        var requestedItems = request.Items
            .Select(i => new CheckoutLine(i.VariantId, i.Quantity))
            .OrderBy(i => i.VariantId)
            .ToArray();

        try
        {
            var existing = await FindByIdempotencyKeyAsync(UserId, key, ct);
            if (existing is not null)
            {
                if (!MatchesPayload(existing, recipientName, phone, addressLine, note, requestedItems,
                    paymentMethod, couponCode, request.WalletClaimId, request.ExpectedTotalAmount))
                    return IdempotencyConflict();

                return paymentMethod == PaymentMethod.VnPay
                    ? await ReplayVnPayOrderAsync(existing.Id, UserId, key, recipientName,
                        phone, addressLine, note, requestedItems, paymentMethod, couponCode, request.WalletClaimId,
                        request.ExpectedTotalAmount, ct)
                    : Ok(ToResponse(existing));
            }

            if (requestedItems.Select(i => i.VariantId).Distinct().Count() != requestedItems.Length)
            {
                const string message = "Mỗi biến thể chỉ được xuất hiện một lần trong danh sách sản phẩm.";
                return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
                    new Dictionary<string, string[]> { ["items"] = [message] });
            }

            var order = await CreateOrderInTransactionAsync(
                UserId, key, recipientName, phone, addressLine, note, requestedItems, paymentMethod,
                couponCode, request.WalletClaimId, cartVersion, request.ExpectedTotalAmount, ct);

            return StatusCode(StatusCodes.Status201Created, ToResponse(order));
        }
        catch (CheckoutRejectedException ex)
        {
            var replay = await TryResolveIdempotencyReplayAsync(
                UserId, key, recipientName, phone, addressLine, note, requestedItems, paymentMethod,
                couponCode, request.WalletClaimId, request.ExpectedTotalAmount, ct);
            if (replay is not null)
            {
                return replay;
            }

            return CheckoutProblem(ex);
        }
        catch (DbUpdateConcurrencyException)
        {
            var replay = await TryResolveIdempotencyReplayAsync(
                UserId, key, recipientName, phone, addressLine, note, requestedItems, paymentMethod,
                couponCode, request.WalletClaimId, request.ExpectedTotalAmount, ct);
            if (replay is not null)
            {
                return replay;
            }

            return CartChanged();
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // The transaction has been disposed/rolled back before replay is checked.
            db.ChangeTracker.Clear();
            try
            {
                var racedOrder = await FindByIdempotencyKeyAsync(UserId, key, ct);
                if (racedOrder is not null)
                {
                    if (!MatchesPayload(racedOrder, recipientName, phone, addressLine, note, requestedItems,
                        paymentMethod, couponCode, request.WalletClaimId, request.ExpectedTotalAmount))
                        return IdempotencyConflict();

                    return paymentMethod == PaymentMethod.VnPay
                        ? await ReplayVnPayOrderAsync(racedOrder.Id, UserId, key, recipientName,
                            phone, addressLine, note, requestedItems, paymentMethod, couponCode, request.WalletClaimId,
                            request.ExpectedTotalAmount, ct)
                        : Ok(ToResponse(racedOrder));
                }
            }
            catch (Exception replayException) when (replayException is not OperationCanceledException)
            {
                logger.LogError(replayException, "Failed to resolve an order idempotency race.");
                return OrderCreateFailed();
            }

            logger.LogError(ex, "Order creation hit a unique constraint unrelated to an idempotency replay.");
            return OrderCreateFailed();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Order creation failed unexpectedly.");
            return OrderCreateFailed();
        }
    }

    private async Task<Order> CreateOrderInTransactionAsync(
        string userId,
        string idempotencyKey,
        string recipientName,
        string phone,
        string addressLine,
        string? note,
        IReadOnlyList<CheckoutLine> requestedItems,
        PaymentMethod paymentMethod,
        string? couponCode,
        int? walletClaimId,
        string? cartVersion,
        long? expectedTotalAmount,
        CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // Recheck inside the transaction so a concurrent request using this key is not processed twice.
            var existing = await FindByIdempotencyKeyAsync(userId, idempotencyKey, ct);
            if (existing is not null)
            {
                if (MatchesPayload(existing, recipientName, phone, addressLine, note,
                    requestedItems, paymentMethod, couponCode, walletClaimId, expectedTotalAmount))
                {
                    throw new CheckoutRejectedException(
                        StatusCodes.Status200OK, "IDEMPOTENT_REPLAY", string.Empty, order: existing);
                }

                throw new CheckoutRejectedException(
                    StatusCodes.Status409Conflict, "IDEMPOTENCY_CONFLICT",
                    "Idempotency-Key đã được dùng cho nội dung đặt hàng khác.");
            }

            var cart = await db.Carts
                .Include(c => c.Items)
                    .ThenInclude(i => i.Variant)
                        .ThenInclude(v => v.Product)
                            .ThenInclude(p => p.Category)
                .FirstOrDefaultAsync(c => c.UserId == userId, ct);

            var currentCartVersion = CartVersion.Format(cart?.Version ?? 0);
            if (cartVersion is not null
                && !string.Equals(cartVersion, currentCartVersion, StringComparison.Ordinal))
            {
                throw new CheckoutRejectedException(
                    StatusCodes.Status409Conflict, "CART_CHANGED",
                    "Giỏ hàng đã thay đổi. Vui lòng tải lại giỏ hàng.");
            }

            if (cart is null || cart.Items.Count == 0)
            {
                throw new CheckoutRejectedException(
                    StatusCodes.Status409Conflict, "CART_EMPTY", "Giỏ hàng đang trống.");
            }

            var cartItems = cart.Items.OrderBy(i => i.VariantId).ToList();
            if (!CartMatchesRequest(cartItems, requestedItems))
            {
                throw new CheckoutRejectedException(
                    StatusCodes.Status409Conflict, "CART_CHANGED",
                    "Nội dung giỏ hàng đã thay đổi. Vui lòng tải lại giỏ hàng.");
            }

            foreach (var item in cartItems)
            {
                if (!item.Variant.IsActive || !item.Variant.Product.IsActive || !item.Variant.Product.Category.IsActive)
                {
                    throw new CheckoutRejectedException(
                        StatusCodes.Status409Conflict, "PRODUCT_UNAVAILABLE",
                        "Một sản phẩm trong giỏ không còn được kinh doanh.", item.VariantId);
                }

                if (item.Quantity > item.Variant.StockQuantity)
                {
                    throw new CheckoutRejectedException(
                        StatusCodes.Status409Conflict, "INSUFFICIENT_STOCK",
                        "Tồn kho hiện tại không đủ cho số lượng trong giỏ.",
                        item.VariantId, item.Variant.StockQuantity);
                }
            }

            var nowUtc = DateTime.UtcNow;
            CheckoutQuote quote;
            var flashSalePrices = await FlashSalePricing.LoadActivePricesAsync(
                db, cartItems.ToDictionary(item => item.VariantId, item => item.Quantity), nowUtc, ct);
            var appliedFlashSales = new Dictionary<int, ActiveFlashSalePrice>();
            var effectivePrices = new Dictionary<int, long>();
            foreach (var item in cartItems)
            {
                if (flashSalePrices.TryGetValue(item.VariantId, out var flashSalePrice))
                {
                    appliedFlashSales.Add(item.VariantId, flashSalePrice);
                    effectivePrices.Add(item.VariantId, flashSalePrice.SalePrice);
                }
                else
                {
                    effectivePrices.Add(item.VariantId, item.Variant.Price);
                }
            }
            try
            {
                var subtotal = CheckoutPricingService.CalculateSubtotal(
                    cartItems.Select(item => (effectivePrices[item.VariantId], item.Quantity)));
                quote = await pricing.CalculateAsync(subtotal, couponCode, nowUtc, ct, userId, walletClaimId);
            }
            catch (CheckoutPricingException ex)
            {
                throw new CheckoutRejectedException(
                    ex.StatusCode, ex.Code, ex.Message, ex.VariantId, ex.AvailableQuantity, innerException: ex);
            }
            catch (OverflowException ex)
            {
                throw new CheckoutRejectedException(
                    StatusCodes.Status422UnprocessableEntity, "ORDER_AMOUNT_INVALID",
                    "Tổng tiền đơn hàng vượt giới hạn được hỗ trợ.", innerException: ex);
            }

            if (expectedTotalAmount.HasValue && expectedTotalAmount.Value != quote.TotalAmount)
            {
                throw new CheckoutRejectedException(
                    StatusCodes.Status409Conflict, "CHECKOUT_CHANGED",
                    "Tổng tiền đã thay đổi. Vui lòng xem lại báo giá trước khi đặt hàng.");
            }

            // Atomic conditional updates prevent two orders from selling the same remaining units.
            foreach (var item in cartItems)
            {
                var priceAtRead = item.Variant.Price;
                var affected = await db.ProductVariants
                    .Where(v => v.Id == item.VariantId
                        && v.IsActive
                        && v.Product.IsActive
                        && v.Product.Category.IsActive
                        && v.Price == priceAtRead
                        && v.StockQuantity >= item.Quantity)
                    .ExecuteUpdateAsync(update => update.SetProperty(
                        v => v.StockQuantity, v => v.StockQuantity - item.Quantity), ct);

                if (affected == 0)
                {
                    var current = await db.ProductVariants.AsNoTracking()
                        .Where(v => v.Id == item.VariantId)
                        .Select(v => new
                        {
                            v.IsActive,
                            v.Price,
                            v.StockQuantity,
                            ProductIsActive = v.Product.IsActive,
                            CategoryIsActive = v.Product.Category.IsActive
                        })
                        .FirstOrDefaultAsync(ct);

                    if (current is null || !current.IsActive || !current.ProductIsActive || !current.CategoryIsActive)
                    {
                        throw new CheckoutRejectedException(
                            StatusCodes.Status409Conflict, "PRODUCT_UNAVAILABLE",
                            "Một sản phẩm trong giỏ không còn được kinh doanh.", item.VariantId);
                    }

                    if (current.Price != priceAtRead)
                    {
                        throw new CheckoutRejectedException(
                            StatusCodes.Status409Conflict, "PRICE_CHANGED",
                            "Giá sản phẩm vừa thay đổi. Vui lòng kiểm tra lại giỏ hàng.", item.VariantId);
                    }

                    throw new CheckoutRejectedException(
                        StatusCodes.Status409Conflict, "INSUFFICIENT_STOCK",
                        "Tồn kho hiện tại không đủ cho số lượng trong giỏ.",
                        item.VariantId, current.StockQuantity);
                }
            }

            foreach (var item in cartItems)
            {
                if (!appliedFlashSales.TryGetValue(item.VariantId, out var flashSalePrice))
                {
                    continue;
                }

                if (!await FlashSalePricing.TryReserveAsync(
                        db, flashSalePrice.FlashSaleItemId, item.VariantId, item.Quantity,
                        flashSalePrice.SalePrice, item.Variant.Price, nowUtc, ct))
                {
                    throw new CheckoutRejectedException(
                        StatusCodes.Status409Conflict, "FLASH_SALE_CHANGED",
                        "Flash Sale đã thay đổi hoặc hết suất. Vui lòng tải lại checkout.", item.VariantId);
                }
            }

            if (!await pricing.TryConsumeAsync(quote, nowUtc, ct, userId))
            {
                throw new CheckoutRejectedException(
                    StatusCodes.Status409Conflict, "COUPON_UNAVAILABLE",
                    "Mã giảm giá không hợp lệ hoặc hiện không còn khả dụng.");
            }

            var order = new Order
            {
                OrderNumber = ($"DH{Guid.NewGuid():N}").ToUpperInvariant()[..20],
                UserId = userId,
                RecipientName = recipientName,
                Phone = phone,
                AddressLine = addressLine,
                Note = note,
                PaymentMethod = paymentMethod,
                OrderStatus = paymentMethod == PaymentMethod.VnPay
                    ? OrderStatus.PendingPayment
                    : OrderStatus.PendingConfirmation,
                PaymentStatus = PaymentStatus.Unpaid,
                Subtotal = quote.Subtotal,
                CouponId = quote.Coupon?.Id,
                CouponCode = quote.CouponCode,
                WalletClaimId = quote.WalletClaimId,
                FreeShippingReason = quote.FreeShippingReason,
                DiscountAmount = quote.DiscountAmount,
                ShippingFee = quote.ShippingFee,
                TotalAmount = quote.TotalAmount,
                IdempotencyKey = idempotencyKey
            };

            if (paymentMethod == PaymentMethod.VnPay)
            {
                order.Payments.Add(CreateVnPayPayment(order));
            }

            foreach (var item in cartItems)
            {
                var variant = item.Variant;
                order.Items.Add(new OrderItem
                {
                    ProductId = variant.ProductId,
                    VariantId = variant.Id,
                    FlashSaleItemId = appliedFlashSales.TryGetValue(variant.Id, out var appliedSale)
                        ? appliedSale.FlashSaleItemId
                        : null,
                    ProductName = variant.Product.Name,
                    VariantName = variant.Name,
                    ImageUrl = variant.ImageUrl ?? variant.Product.ThumbnailUrl,
                    UnitPrice = effectivePrices[variant.Id],
                    Quantity = item.Quantity,
                    LineTotal = checked(effectivePrices[variant.Id] * item.Quantity)
                });
            }

            db.Orders.Add(order);
            await db.SaveChangesAsync(ct);

            db.CartItems.RemoveRange(cartItems);
            cart.Version++;
            cart.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            await transaction.CommitAsync(ct);
            return order;
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            if (ex is OverflowException)
            {
                throw new CheckoutRejectedException(
                    StatusCodes.Status422UnprocessableEntity, "ORDER_AMOUNT_INVALID",
                    "Tổng tiền đơn hàng vượt giới hạn được hỗ trợ.", innerException: ex);
            }
            throw;
        }
    }

    private Task<Order?> FindByIdempotencyKeyAsync(string userId, string key, CancellationToken ct) =>
        db.Orders.AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.UserId == userId && o.IdempotencyKey == key, ct);

    private static bool CartMatchesRequest(
        IReadOnlyList<CartItem> cartItems,
        IReadOnlyList<CheckoutLine> requestedItems) =>
        cartItems.Count == requestedItems.Count
        && cartItems.OrderBy(i => i.VariantId)
            .Zip(requestedItems.OrderBy(i => i.VariantId))
            .All(pair => pair.First.VariantId == pair.Second.VariantId
                && pair.First.Quantity == pair.Second.Quantity);

    private static bool MatchesPayload(
        Order order,
        string recipientName,
        string phone,
        string addressLine,
        string? note,
        IReadOnlyList<CheckoutLine> requestedItems,
        PaymentMethod paymentMethod,
        string? couponCode,
        int? walletClaimId,
        long? expectedTotalAmount)
    {
        if (order.RecipientName != recipientName
            || order.Phone != phone
            || order.AddressLine != addressLine
            || order.Note != note
            || order.PaymentMethod != paymentMethod
            || order.CouponCode != couponCode
            // A repeat of a manually entered coupon may still omit the wallet ID resolved on its first order.
            || (walletClaimId.HasValue && order.WalletClaimId != walletClaimId)
            || (expectedTotalAmount.HasValue && order.TotalAmount != expectedTotalAmount.Value))
        {
            return false;
        }

        var savedItems = order.Items.OrderBy(i => i.VariantId).ToList();
        return savedItems.Count == requestedItems.Count
            && savedItems.Zip(requestedItems.OrderBy(i => i.VariantId))
                .All(pair => pair.First.VariantId == pair.Second.VariantId
                    && pair.First.Quantity == pair.Second.Quantity);
    }

    private IActionResult CheckoutProblem(CheckoutRejectedException ex)
    {
        if (ex.Order is not null && ex.StatusCode == StatusCodes.Status200OK)
        {
            return new OkObjectResult(ToResponse(ex.Order));
        }

        var result = ApiProblem.Create(ex.StatusCode, ex.Code, ex.Message);
        if (result.Value is ProblemDetails problem)
        {
            if (ex.VariantId is not null) problem.Extensions["variantId"] = ex.VariantId;
            if (ex.AvailableQuantity is not null) problem.Extensions["availableQuantity"] = ex.AvailableQuantity;
        }
        return result;
    }

    private static ObjectResult IdempotencyConflict() =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "IDEMPOTENCY_CONFLICT",
            "Idempotency-Key đã được dùng cho nội dung đặt hàng khác.");

    private static ObjectResult CartChanged() =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "CART_CHANGED",
            "Giỏ hàng vừa thay đổi. Vui lòng tải lại giỏ hàng.");

    private static ObjectResult OrderCreateFailed() =>
        ApiProblem.Create(StatusCodes.Status500InternalServerError, "ORDER_CREATE_FAILED",
            "Không thể tạo đơn hàng lúc này. Vui lòng thử lại.");

    private static ObjectResult InvalidCheckoutRequest(string field, string message) =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
            new Dictionary<string, string[]> { [field] = [message] });

    private async Task<IActionResult?> TryResolveIdempotencyReplayAsync(
        string userId,
        string key,
        string recipientName,
        string phone,
        string addressLine,
        string? note,
        IReadOnlyList<CheckoutLine> requestedItems,
        PaymentMethod paymentMethod,
        string? couponCode,
        int? walletClaimId,
        long? expectedTotalAmount,
        CancellationToken ct)
    {
        Order? existing;
        try
        {
            // The checkout transaction has been rolled back and disposed before this query.
            existing = await FindByIdempotencyKeyAsync(userId, key, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to resolve an order idempotency replay after checkout rejection.");
            return OrderCreateFailed();
        }

        if (existing is null)
        {
            return null;
        }

        if (!MatchesPayload(existing, recipientName, phone, addressLine, note, requestedItems,
            paymentMethod, couponCode, walletClaimId, expectedTotalAmount))
            return IdempotencyConflict();

        return paymentMethod == PaymentMethod.VnPay
            ? await ReplayVnPayOrderAsync(existing.Id, userId, key, recipientName,
                phone, addressLine, note, requestedItems, paymentMethod, couponCode, walletClaimId, expectedTotalAmount, ct)
            : new OkObjectResult(ToResponse(existing));
    }

    private async Task<IActionResult> ReplayVnPayOrderAsync(
        int orderId,
        string userId,
        string key,
        string recipientName,
        string phone,
        string addressLine,
        string? note,
        IReadOnlyList<CheckoutLine> requestedItems,
        PaymentMethod paymentMethod,
        string? couponCode,
        int? walletClaimId,
        long? expectedTotalAmount,
        CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // Match the callback's Order-first lock so a retry cannot race its Payment transition.
            var lockedOrder = await db.Orders
                .FromSqlInterpolated($"SELECT * FROM [Orders] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {orderId}")
                .SingleOrDefaultAsync(ct);
            if (lockedOrder is null)
            {
                await transaction.CommitAsync(ct);
                return IdempotencyConflict();
            }

            var order = await db.Orders
                .Include(item => item.Items.OrderBy(orderItem => orderItem.Id))
                .Include(item => item.Payments)
                .SingleOrDefaultAsync(item => item.Id == orderId && item.UserId == userId, ct);
            if (order is null || order.IdempotencyKey != key
                || !MatchesPayload(order, recipientName, phone, addressLine, note, requestedItems,
                    paymentMethod, couponCode, walletClaimId, expectedTotalAmount))
            {
                await transaction.CommitAsync(ct);
                return IdempotencyConflict();
            }

            if (paymentMethod != PaymentMethod.VnPay || order.PaymentMethod != PaymentMethod.VnPay)
            {
                await transaction.CommitAsync(ct);
                return IdempotencyConflict();
            }

            if (order.PaymentStatus == PaymentStatus.Paid
                || order.Payments.Any(payment => payment.Status == PaymentAttemptStatus.Succeeded))
            {
                await transaction.CommitAsync(ct);
                return Ok(ToResponse(order));
            }

            if (order.OrderStatus != OrderStatus.PendingPayment)
            {
                await transaction.CommitAsync(ct);
                return ApiProblem.Create(StatusCodes.Status409Conflict,
                    "ORDER_NOT_PAYABLE", "This order can no longer be paid.");
            }

            var nowUtc = DateTime.UtcNow;
            var orderDeadline = PaymentResponsePolicy.GetVnPayDeadline(order);
            if (orderDeadline is null || PaymentResponsePolicy.NormalizeUtc(nowUtc) >= orderDeadline.Value)
            {
                await transaction.CommitAsync(ct);
                return ApiProblem.Create(StatusCodes.Status409Conflict,
                    "PAYMENT_RETRY_UNAVAILABLE", "The original VNPay payment window has expired.");
            }
            var latestAttempt = PaymentResponsePolicy.LatestAttempt(order);
            if (PaymentResponsePolicy.HasUsableUrl(latestAttempt, nowUtc))
            {
                await transaction.CommitAsync(ct);
                return Ok(ToResponse(order));
            }

            var expiredPending = latestAttempt?.Status == PaymentAttemptStatus.Pending
                && (latestAttempt.ExpiresAt is null
                    || PaymentResponsePolicy.IsExpiredPendingAttempt(latestAttempt, nowUtc));
            var retryableFinalAttempt = latestAttempt?.Status is PaymentAttemptStatus.Failed
                or PaymentAttemptStatus.Expired;
            if (!expiredPending && !retryableFinalAttempt)
            {
                await transaction.CommitAsync(ct);
                return ApiProblem.Create(StatusCodes.Status409Conflict,
                    "PAYMENT_RETRY_UNAVAILABLE", "The latest payment attempt cannot be retried.");
            }

            var pendingAttempts = order.Payments
                .Where(payment => payment.Status == PaymentAttemptStatus.Pending)
                .ToList();
            if (pendingAttempts.Any(pending => pending.ExpiresAt is not null
                && !PaymentResponsePolicy.IsExpiredPendingAttempt(pending, nowUtc)))
            {
                await transaction.CommitAsync(ct);
                return ApiProblem.Create(StatusCodes.Status409Conflict,
                    "PAYMENT_ATTEMPT_ACTIVE", "An active payment attempt already exists for this order.");
            }

            foreach (var pending in pendingAttempts)
            {
                pending.Status = PaymentAttemptStatus.Expired;
            }

            order.Payments.Add(CreateVnPayPayment(order));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Ok(ToResponse(order));
        }
        catch (CheckoutRejectedException ex)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return CheckoutProblem(ex);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private Payment CreateVnPayPayment(Order order)
    {
        if (order.TotalAmount <= 0)
        {
            throw new CheckoutRejectedException(
                StatusCodes.Status422UnprocessableEntity, "ORDER_AMOUNT_INVALID",
                "VNPay requires a positive order amount.");
        }

        long vnpAmount;
        try
        {
            vnpAmount = checked(order.TotalAmount * 100);
        }
        catch (OverflowException ex)
        {
            throw new CheckoutRejectedException(
                StatusCodes.Status422UnprocessableEntity, "ORDER_AMOUNT_INVALID",
                "The order amount exceeds the supported VNPay range.", innerException: ex);
        }

        if (vnpAmount.ToString(CultureInfo.InvariantCulture).Length > 12
            || vnpAmount > MaxVnPayAmount)
        {
            throw new CheckoutRejectedException(
                StatusCodes.Status422UnprocessableEntity, "ORDER_AMOUNT_INVALID",
                "The order amount exceeds the supported VNPay range.");
        }

        var createdAt = DateTime.UtcNow;
        var expiresAt = PaymentResponsePolicy.GetVnPayDeadline(order) ?? createdAt.Add(VnPayPaymentTtl);
        var txnRef = Guid.NewGuid().ToString("N");
        string paymentUrl;
        try
        {
            paymentUrl = vnPay.CreatePaymentUrl(new Dictionary<string, string?>
            {
                ["vnp_Version"] = "2.1.0",
                ["vnp_Command"] = "pay",
                ["vnp_TxnRef"] = txnRef,
                ["vnp_Amount"] = vnpAmount.ToString(CultureInfo.InvariantCulture),
                ["vnp_CurrCode"] = "VND",
                ["vnp_OrderInfo"] = $"Thanh toan don hang {order.OrderNumber}",
                ["vnp_OrderType"] = "other",
                ["vnp_Locale"] = "vn",
                ["vnp_IpAddr"] = GetVnPayClientIp(HttpContext.Connection.RemoteIpAddress),
                ["vnp_CreateDate"] = createdAt.AddHours(7).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
                ["vnp_ExpireDate"] = expiresAt.AddHours(7).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)
            });
        }
        catch (Exception ex) when (ex is VnPayConfigurationException or OptionsValidationException)
        {
            throw new CheckoutRejectedException(
                StatusCodes.Status503ServiceUnavailable, "VNPAY_NOT_CONFIGURED",
                "VNPay is not configured for this environment.", innerException: ex);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OverflowException)
        {
            throw new CheckoutRejectedException(
                StatusCodes.Status500InternalServerError, "PAYMENT_CREATE_FAILED",
                "Unable to create the VNPay payment request.", innerException: ex);
        }

        if (string.IsNullOrWhiteSpace(paymentUrl) || paymentUrl.Length > 2000)
        {
            throw new CheckoutRejectedException(
                StatusCodes.Status500InternalServerError, "PAYMENT_CREATE_FAILED",
                "Unable to create the VNPay payment request.");
        }

        return new Payment
        {
            Provider = "vnpay",
            Status = PaymentAttemptStatus.Pending,
            IsPrimary = false,
            Amount = order.TotalAmount,
            TxnRef = txnRef,
            PaymentUrl = paymentUrl,
            CreatedAt = createdAt,
            ExpiresAt = expiresAt
        };
    }

    private bool IsVnPayConfigured()
    {
        try
        {
            return vnPayOptionsValidator.Validate(Options.DefaultName, vnPayOptions.Value).Succeeded;
        }
        catch (Exception ex) when (ex is InvalidOperationException or OptionsValidationException)
        {
            return false;
        }
    }

    private static string GetVnPayClientIp(IPAddress? ipAddress)
    {
        if (ipAddress is null || IPAddress.IsLoopback(ipAddress))
        {
            return "127.0.0.1";
        }

        if (ipAddress.IsIPv4MappedToIPv6)
        {
            ipAddress = ipAddress.MapToIPv4();
        }

        return ipAddress.ToString();
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };

    private OrderResponse ToResponse(Order order)
    {
        var latestPayment = order.PaymentMethod == PaymentMethod.VnPay
            ? PaymentResponsePolicy.LatestAttempt(order)
            : null;
        var orderHasSucceededPayment = order.PaymentStatus == PaymentStatus.Paid
            || order.Payments.Any(payment => payment.Status == PaymentAttemptStatus.Succeeded);
        var mayExposePayment = latestPayment is not null
            && !orderHasSucceededPayment
            && order.OrderStatus != OrderStatus.Cancelled;
        var paymentUrl = mayExposePayment
            && PaymentResponsePolicy.HasUsableUrl(latestPayment, DateTime.UtcNow)
                ? latestPayment!.PaymentUrl
                : null;
        var txnRef = mayExposePayment ? latestPayment!.TxnRef : null;
        DateTime? paymentExpiresAt = mayExposePayment && latestPayment!.ExpiresAt is DateTime expiresAt
            ? PaymentResponsePolicy.NormalizeUtc(expiresAt)
            : null;

        return new OrderResponse(
            order.Id,
            order.OrderNumber,
            DateTime.SpecifyKind(order.CreatedAt, DateTimeKind.Utc),
            StatusText(order.OrderStatus),
            PaymentMethodText(order.PaymentMethod),
            StatusText(order.PaymentStatus),
            order.CouponCode,
            new ShippingAddressRequest
            {
                RecipientName = order.RecipientName,
                Phone = order.Phone,
                AddressLine = order.AddressLine
            },
            order.Note,
            order.Items.OrderBy(i => i.Id)
                .Select(i => new OrderItemResponse(
                    i.ProductId, i.VariantId, i.ProductName, i.VariantName,
                    Request.ToAbsoluteUrl(i.ImageUrl), i.UnitPrice, i.Quantity, i.LineTotal))
                .ToList(),
            order.Subtotal,
            order.DiscountAmount,
            order.ShippingFee,
            order.TotalAmount,
            "VND",
            paymentUrl,
            txnRef,
            paymentExpiresAt,
            order.WalletClaimId,
            order.FreeShippingReason);
    }

    private static string StatusText(OrderStatus status) => status switch
    {
        OrderStatus.PendingPayment => "pending_payment",
        OrderStatus.PendingConfirmation => "pending_confirmation",
        OrderStatus.Confirmed => "confirmed",
        OrderStatus.Shipping => "shipping",
        OrderStatus.Delivered => "delivered",
        OrderStatus.Cancelled => "cancelled",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    private static string StatusText(PaymentStatus status) => status switch
    {
        PaymentStatus.Unpaid => "unpaid",
        PaymentStatus.Paid => "paid",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    private static string PaymentMethodText(PaymentMethod method) => method switch
    {
        PaymentMethod.Cod => "cod",
        _ => method.ToString().ToLowerInvariant()
    };

    private sealed record CheckoutLine(int VariantId, int Quantity);

    private sealed class CheckoutRejectedException(
        int statusCode,
        string code,
        string message,
        int? variantId = null,
        int? availableQuantity = null,
        Order? order = null,
        Exception? innerException = null)
        : Exception(message, innerException)
    {
        public int StatusCode { get; } = statusCode;
        public string Code { get; } = code;
        public int? VariantId { get; } = variantId;
        public int? AvailableQuantity { get; } = availableQuantity;
        public Order? Order { get; } = order;
    }
}
