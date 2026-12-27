using System.Text.Json.Serialization;

namespace ElectronicsStore.Api.Dtos.Payments;

public sealed record VnPayReturnResponse(
    [property: JsonPropertyName("orderId")] int OrderId,
    [property: JsonPropertyName("orderNumber")] string OrderNumber,
    [property: JsonPropertyName("paymentStatus")] string PaymentStatus);
