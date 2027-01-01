using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Dtos.Orders;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Checkout;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElectronicsStore.Api.Controllers;

[ApiController]
[Route("api/checkout")]
[Authorize(Roles = AppRoles.Customer)]
[Produces("application/json")]
public sealed class CheckoutController(CheckoutPricingService pricing) : ControllerBase
{
    [HttpPost("preview")]
    [ProducesResponseType<CheckoutPreviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CheckoutPreviewResponse>> Preview(
        CheckoutPreviewRequest request,
        CancellationToken ct)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.CartVersion))
        {
            const string message = "Cần gửi cartVersion của giỏ hàng.";
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
                new Dictionary<string, string[]> { ["cartVersion"] = [message] });
        }

        var couponCode = CheckoutPricingService.NormalizeCouponCode(request.CouponCode);
        if (couponCode is { Length: > 50 })
        {
            const string message = "couponCode không được dài quá 50 ký tự.";
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
                new Dictionary<string, string[]> { ["couponCode"] = [message] });
        }

        try
        {
            return Ok(await pricing.PreviewAsync(
                User.GetUserId()!, request.CartVersion.Trim(), couponCode, ct, request.WalletClaimId));
        }
        catch (CheckoutPricingException ex)
        {
            return PricingProblem(ex);
        }
        catch (OverflowException)
        {
            return ApiProblem.Create(StatusCodes.Status422UnprocessableEntity,
                "ORDER_AMOUNT_INVALID", "Tổng tiền đơn hàng vượt giới hạn được hỗ trợ.");
        }
    }

    private static ObjectResult PricingProblem(CheckoutPricingException ex)
    {
        var result = ApiProblem.Create(ex.StatusCode, ex.Code, ex.Message);
        if (result.Value is ProblemDetails problem)
        {
            if (ex.VariantId is not null) problem.Extensions["variantId"] = ex.VariantId;
            if (ex.AvailableQuantity is not null) problem.Extensions["availableQuantity"] = ex.AvailableQuantity;
        }

        return result;
    }
}
