using System.Security.Claims;
using System.Text;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ElectronicsStore.Api.Services;

public interface IJwtTokenService
{
    /// <summary>Tạo access token cho user kèm danh sách role.</summary>
    (string Token, DateTime ExpiresAt) CreateToken(AppUser user, IEnumerable<string> roles);
}

public class JwtTokenService(IConfiguration config) : IJwtTokenService
{
    public (string Token, DateTime ExpiresAt) CreateToken(AppUser user, IEnumerable<string> roles)
    {
        var jwt = config.GetSection("Jwt");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt["Key"]!));
        var minutes = jwt.GetValue("ExpiresInMinutes", 120);
        var expiresAt = DateTime.UtcNow.AddMinutes(minutes);

        // Tên claim ngắn gọn: sub (id), email, name, role. Xem AppClaimTypes.
        var claims = new List<Claim>
        {
            new(AppClaimTypes.UserId, user.Id),
            new(AppClaimTypes.Email, user.Email ?? string.Empty),
            new(AppClaimTypes.Name, user.FullName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(AppClaimTypes.Stamp, TokenRevocation.StampOf(user.SecurityStamp))
        };
        claims.AddRange(roles.Select(role => new Claim(AppClaimTypes.Role, role)));

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = jwt["Issuer"],
            Audience = jwt["Audience"],
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };

        var token = new JsonWebTokenHandler().CreateToken(descriptor);
        return (token, expiresAt);
    }
}
