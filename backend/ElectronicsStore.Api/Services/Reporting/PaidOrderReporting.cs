using ElectronicsStore.Api.Entities;

namespace ElectronicsStore.Api.Services.Reporting;

public sealed record PaidOrderRevenueInput(DateTime PaidAt, long TotalAmount, long ShippingFee);

public static class PaidOrderReporting
{
    public static IQueryable<Order> EligiblePaidOrders(this IQueryable<Order> orders) =>
        orders.Where(order => order.PaymentStatus == PaymentStatus.Paid
            && order.PaidAt != null
            && order.OrderStatus != OrderStatus.Cancelled);

    public static IQueryable<PaidOrderRevenueInput> RevenueInputs(
        this IQueryable<Order> orders,
        DateTime fromUtc,
        DateTime toUtc) =>
        orders.EligiblePaidOrders()
            .Where(order => order.PaidAt >= fromUtc && order.PaidAt < toUtc)
            .Select(order => new PaidOrderRevenueInput(
                order.PaidAt!.Value, order.TotalAmount, order.ShippingFee));
}
