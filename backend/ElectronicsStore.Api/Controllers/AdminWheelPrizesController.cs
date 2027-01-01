using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Dtos.Loyalty;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElectronicsStore.Api.Controllers;

[ApiController]
[Route("api/admin/wheel-prizes")]
[Authorize(Roles = AppRoles.AdminOrMarketing)]
public sealed class AdminWheelPrizesController(LoyaltyService loyalty) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<AdminWheelPrizeDto>> GetPrizes(CancellationToken ct) =>
        loyalty.GetAdminPrizesAsync(ct);

    [HttpPut]
    public async Task<ActionResult<IReadOnlyList<AdminWheelPrizeDto>>> UpdatePrizes(UpdateWheelRequest request,
        CancellationToken ct)
    {
        try
        {
            return Ok(await loyalty.UpdatePrizesAsync(request, ct));
        }
        catch (LoyaltyException error)
        {
            return ApiProblem.Create(error.Status, error.Code, error.Message);
        }
    }
}
