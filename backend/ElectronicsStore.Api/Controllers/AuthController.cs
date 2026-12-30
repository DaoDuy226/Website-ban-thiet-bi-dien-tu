using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Dtos.Auth;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Extensions;
using ElectronicsStore.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Đăng ký, đăng nhập, xem thông tin tài khoản đang đăng nhập.</summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    IJwtTokenService tokenService) : ControllerBase
{
    /// <summary>Đăng ký tài khoản khách hàng (role Customer).</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimiting.RegisterPolicy)]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var email = request.Email.Trim();
        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "EMAIL_TAKEN", "Email này đã được đăng ký.");
        }

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            FullName = request.FullName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim()
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            var errors = result.Errors
                .GroupBy(e => e.Code.StartsWith("Password") ? "password" : "email")
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
            var message = string.Join(" ", result.Errors.Select(e => e.Description));
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message, errors);
        }

        await userManager.AddToRoleAsync(user, AppRoles.Customer);

        var dto = await ToDtoAsync(user);
        return CreatedAtAction(nameof(Me), dto);
    }

    /// <summary>Đăng nhập bằng email + mật khẩu, trả về JWT.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimiting.LoginPolicy)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            return InvalidCredentials();
        }

        // lockoutOnFailure: sai 5 lần liên tiếp thì khóa 5 phút (mặc định của Identity)
        var check = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (check.IsLockedOut)
        {
            return ApiProblem.Create(StatusCodes.Status403Forbidden, "ACCOUNT_LOCKED",
                "Tài khoản tạm khóa do nhập sai mật khẩu nhiều lần. Vui lòng thử lại sau ít phút.");
        }
        if (!check.Succeeded)
        {
            return InvalidCredentials();
        }

        var roles = await userManager.GetRolesAsync(user);
        var (token, expiresAt) = tokenService.CreateToken(user, roles);
        return Ok(new AuthResponse(token, "Bearer", expiresAt, ToDto(user, roles)));
    }

    /// <summary>Thông tin tài khoản đang đăng nhập (cần token).</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me()
    {
        var userId = User.GetUserId();
        var user = userId is null ? null : await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return ApiProblem.Create(StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Phiên đăng nhập không hợp lệ. Vui lòng đăng nhập lại.");
        }
        return Ok(await ToDtoAsync(user));
    }

    private static ObjectResult InvalidCredentials() =>
        ApiProblem.Create(StatusCodes.Status401Unauthorized, "INVALID_CREDENTIALS", "Email hoặc mật khẩu không đúng.");

    private async Task<UserDto> ToDtoAsync(AppUser user) => ToDto(user, await userManager.GetRolesAsync(user));

    private static UserDto ToDto(AppUser user, IEnumerable<string> roles) =>
        new(user.Id, user.Email ?? string.Empty, user.FullName, user.PhoneNumber, roles.ToList(),
            DateTime.SpecifyKind(user.CreatedAt, DateTimeKind.Utc)); // SQL Server không lưu múi giờ, giá trị luôn là UTC
}
