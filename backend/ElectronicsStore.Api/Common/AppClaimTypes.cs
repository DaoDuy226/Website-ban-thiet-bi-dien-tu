using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ElectronicsStore.Api.Common;

/// <summary>Tên các claim trong JWT của nhóm.</summary>
public static class AppClaimTypes
{
    public const string UserId = JwtRegisteredClaimNames.Sub;   // "sub"
    public const string Email = JwtRegisteredClaimNames.Email;  // "email"
    public const string Name = JwtRegisteredClaimNames.Name;    // "name"
    public const string Role = "role";
    public const string Stamp = "stamp";   // xem TokenRevocation
}

public static class ClaimsPrincipalExtensions
{
    /// <summary>Lấy Id user đang đăng nhập. Dùng trong controller: <c>var userId = User.GetUserId();</c></summary>
    public static string? GetUserId(this ClaimsPrincipal user) => user.FindFirstValue(AppClaimTypes.UserId);
}
