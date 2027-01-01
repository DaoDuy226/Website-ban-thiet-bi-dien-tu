using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Dtos.Loyalty;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElectronicsStore.Api.Controllers;

[ApiController]
[Route("api/loyalty")]
[Authorize(Roles = AppRoles.Customer)]
public sealed class LoyaltyController(LoyaltyService loyalty) : ControllerBase
{
    [HttpGet("me")]
    public Task<LoyaltyProfileDto> GetProfile(CancellationToken ct) =>
        loyalty.GetProfileAsync(User.GetUserId()!, ct);

    [HttpGet("wheel")]
    public Task<WheelDto> GetWheel(CancellationToken ct) =>
        loyalty.GetWheelAsync(User.GetUserId()!, ct);

    [HttpPost("wheel/spin")]
    public async Task<ActionResult<WheelSpinDto>> Spin(CancellationToken ct)
    {
        try
        {
            return await loyalty.SpinAsync(User.GetUserId()!, ct);
        }
        catch (LoyaltyException error)
        {
            return ApiProblem.Create(error.Status, error.Code, error.Message);
        }
    }
}
