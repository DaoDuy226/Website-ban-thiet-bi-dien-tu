using Microsoft.AspNetCore.Mvc;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Kiểm tra API có đang chạy không.</summary>
[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "ok", time = DateTime.UtcNow });
}
