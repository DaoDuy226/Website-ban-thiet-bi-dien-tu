using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Admin;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Admin xem danh sách đơn, chi tiết đơn và chuyển trạng thái đơn. Chỉ Admin.</summary>
[ApiController]
[Route("api/admin/orders")]
[Authorize(Roles = AppRoles.Admin)]
[Produces("application/json")]
public sealed class AdminOrdersController(AppDbContext db, OrderLifecycleService orderLifecycle) : ControllerBase
{
    private const string Currency = "VND";

    /// <summary>Danh sách đơn có lọc theo trạng thái, tìm theo mã đơn và phân trang. Mới nhất lên đầu.</summary>
    [HttpGet]
    [ProducesResponseType<AdminOrderListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminOrderListResponse>> GetList([FromQuery] AdminOrderQuery query, CancellationToken ct)
    {
        if (!AdminPaginationOffset.TryGetSkipOffset(query.Page, query.PageSize, out var offset))
            return InvalidField("page", "Pagination offset exceeds the supported range.");

        var orders = db.Orders.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.OrderStatus))
        {
            if (!OrderEnumText.TryParseOrderStatus(query.OrderStatus, out var orderStatus))
            {
                return InvalidField("orderStatus", "Trạng thái đơn không hợp lệ.");
            }
            orders = orders.Where(o => o.OrderStatus == orderStatus);
        }

        if (!string.IsNullOrWhiteSpace(query.PaymentStatus))
        {
            if (!OrderEnumText.TryParsePaymentStatus(query.PaymentStatus, out var paymentStatus))
            {
                return InvalidField("paymentStatus", "Trạng thái thanh toán không hợp lệ.");
            }
            orders = orders.Where(o => o.PaymentStatus == paymentStatus);
        }

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var keyword = query.Q.Trim().ToUpperInvariant();
            orders = orders.Where(o => o.OrderNumber.Contains(keyword));
        }

        var totalCount = await orders.CountAsync(ct);

        var rows = await orders
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Skip(offset)
            .Take(query.PageSize)
            .Select(o => new
            {
                o.Id, o.OrderNumber, o.CreatedAt, o.OrderStatus, o.PaymentMethod,
                o.PaymentStatus, o.TotalAmount, o.RecipientName
            })
            .ToListAsync(ct);

        var items = rows.Select(o => new AdminOrderListItemDto(
                o.Id,
                o.OrderNumber,
                AsUtc(o.CreatedAt),
                o.OrderStatus.ToText(),
                o.PaymentMethod.ToText(),
                o.PaymentStatus.ToText(),
                o.TotalAmount,
                Currency,
                o.RecipientName))
            .ToList();

        return Ok(new AdminOrderListResponse(query.Page, query.PageSize, totalCount, items));
    }

    /// <summary>Chi tiết một đơn: giá lúc mua, thông tin giao hàng, phương thức và hai trạng thái.</summary>
    [HttpGet("{orderId:int}")]
    [ProducesResponseType<AdminOrderDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminOrderDetailDto>> GetById(int orderId, CancellationToken ct)
    {
        var order = await LoadOrderAsync(orderId, ct);
        return order is null ? OrderNotFound() : Ok(ToDetail(order));
    }

    /// <summary>
    /// Chuyển trạng thái đơn. Gửi kèm trạng thái đang thấy trên màn hình (expectedOrderStatus):
    /// nếu đơn đã bị người khác đổi trước thì trả 409 ORDER_STATUS_CONFLICT để giao diện tải lại.
    /// </summary>
    [HttpPatch("{orderId:int}/status")]
    [ProducesResponseType<AdminOrderDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminOrderDetailDto>> UpdateStatus(
        int orderId, UpdateOrderStatusRequest request, CancellationToken ct)
    {
        if (!OrderEnumText.TryParseOrderStatus(request.ExpectedOrderStatus, out var expected))
        {
            return InvalidField("expectedOrderStatus", "Trạng thái hiện tại không hợp lệ.");
        }
        if (!OrderEnumText.TryParseOrderStatus(request.OrderStatus, out var next))
        {
            return InvalidField("orderStatus", "Trạng thái mới không hợp lệ.");
        }

        var order = await db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null)
        {
            return OrderNotFound();
        }

        if (order.OrderStatus != expected)
        {
            return StatusConflict();
        }

        var transitionError = OrderStatusRules.CheckTransition(order, next);
        if (transitionError is not null)
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "INVALID_STATUS_TRANSITION", transitionError);
        }

        if (next == OrderStatus.Cancelled)
        {
            OrderCancellationResult cancellation;
            try
            {
                cancellation = await orderLifecycle.CancelAdminOrderAsync(orderId, expected, ct);
            }
            catch (OrderResourceReleaseException)
            {
                return ApiProblem.Create(StatusCodes.Status409Conflict, "ORDER_RESOURCE_RELEASE_FAILED",
                    "The order could not be cancelled safely. Please contact support.");
            }

            if (cancellation == OrderCancellationResult.NotFound)
                return OrderNotFound();
            if (cancellation == OrderCancellationResult.Conflict)
                return StatusConflict();
            if (cancellation == OrderCancellationResult.NotEligible)
                return ApiProblem.Create(StatusCodes.Status409Conflict, "ORDER_CANNOT_BE_CANCELLED",
                    "Only unpaid orders pending confirmation or confirmed can be cancelled.");

            var cancelledOrder = await LoadOrderAsync(orderId, ct);
            return cancelledOrder is null ? OrderNotFound() : Ok(ToDetail(cancelledOrder));
        }

        var now = DateTime.UtcNow;
        // Giao COD thành công = đã thu tiền
        var collectsCod = next == OrderStatus.Delivered
            && order.PaymentMethod == PaymentMethod.Cod
            && order.PaymentStatus == PaymentStatus.Unpaid;
        var newPaymentStatus = collectsCod ? PaymentStatus.Paid : order.PaymentStatus;
        DateTime? newPaidAt = collectsCod ? now : order.PaidAt;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Chỉ cập nhật nếu trạng thái trong DB vẫn đúng là trạng thái admin đang thấy.
        // Hai admin bấm cùng lúc thì chỉ một người thành công, người còn lại nhận 409.
        var updated = await db.Orders
            .Where(o => o.Id == orderId && o.OrderStatus == expected)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.OrderStatus, next)
                .SetProperty(o => o.PaymentStatus, newPaymentStatus)
                .SetProperty(o => o.PaidAt, newPaidAt)
                .SetProperty(o => o.UpdatedAt, now), ct);

        if (updated == 0)
        {
            return StatusConflict();
        }

        await transaction.CommitAsync(ct);

        var fresh = await LoadOrderAsync(orderId, ct);
        return Ok(ToDetail(fresh!));
    }

    private Task<Order?> LoadOrderAsync(int orderId, CancellationToken ct) =>
        db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.User)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct);

    private AdminOrderDetailDto ToDetail(Order o) => new(
        o.Id,
        o.OrderNumber,
        AsUtc(o.CreatedAt),
        o.UpdatedAt is null ? null : AsUtc(o.UpdatedAt.Value),
        o.OrderStatus.ToText(),
        o.PaymentMethod.ToText(),
        o.PaymentStatus.ToText(),
        o.PaidAt is null ? null : AsUtc(o.PaidAt.Value),
        Currency,
        o.User?.Email ?? string.Empty,
        new ShippingAddressDto(o.RecipientName, o.Phone, o.AddressLine),
        o.Note,
        o.Items
            .OrderBy(i => i.Id)
            .Select(i => new AdminOrderItemDto(
                i.ProductId, i.VariantId, i.ProductName, i.VariantName,
                Request.ToAbsoluteUrl(i.ImageUrl), i.UnitPrice, i.Quantity, i.LineTotal))
            .ToList(),
        o.Subtotal,
        o.CouponCode,
        o.DiscountAmount,
        o.ShippingFee,
        o.TotalAmount);

    /// <summary>SQL Server trả DateTime không kèm múi giờ; đánh dấu là UTC để JSON có đuôi "Z".</summary>
    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static ObjectResult OrderNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "ORDER_NOT_FOUND", "Không tìm thấy đơn hàng.");

    private static ObjectResult StatusConflict() =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "ORDER_STATUS_CONFLICT",
            "Trạng thái đơn đã thay đổi. Hãy tải lại đơn trước khi thao tác tiếp.");

    private static ObjectResult InvalidField(string field, string message) =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
            new Dictionary<string, string[]> { [field] = [message] });
}
