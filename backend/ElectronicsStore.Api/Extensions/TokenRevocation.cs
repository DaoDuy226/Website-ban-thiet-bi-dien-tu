using System.Security.Cryptography;
using System.Text;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ElectronicsStore.Api.Extensions;

/// <summary>
/// Làm token cũ hết hiệu lực ngay khi tài khoản bị đổi role, đổi mật khẩu, bị khóa dài hạn hoặc bị xóa.
/// Token mang claim "stamp" tính từ SecurityStamp của tài khoản. Identity đổi SecurityStamp thì claim cũ không còn khớp.
/// </summary>
public static class TokenRevocation
{
    /// <summary>Giá trị claim "stamp". Dùng bản băm vì token đọc được ở trình duyệt, không nên lộ SecurityStamp gốc.</summary>
    public static string StampOf(string? securityStamp) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("jwt:" + securityStamp)), 0, 16);

    public static IServiceCollection AddTokenRevocationCheck(this IServiceCollection services)
    {
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.Events ??= new JwtBearerEvents();
            options.Events.OnTokenValidated = ValidateAsync;
        });
        return services;
    }

    private static async Task ValidateAsync(TokenValidatedContext context)
    {
        var userId = context.Principal?.GetUserId();
        var stamp = context.Principal?.FindFirst(AppClaimTypes.Stamp)?.Value;
        if (userId is null || stamp is null)
        {
            context.Fail("Token thiếu thông tin tài khoản.");
            return;
        }

        var services = context.HttpContext.RequestServices;
        var user = await services.GetRequiredService<AppDbContext>().Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.SecurityStamp, u.LockoutEnd })
            .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

        if (user is null || stamp != StampOf(user.SecurityStamp))
        {
            context.Fail("Tài khoản đã thay đổi, cần đăng nhập lại.");
            return;
        }

        // Khóa tạm do sai mật khẩu (5 phút) chỉ chặn đăng nhập mới. Nếu chặn cả token đang dùng thì ai cũng có thể
        // cố ý nhập sai mật khẩu để đá người khác ra khỏi web. Khóa dài hơn mức đó là quản trị viên khóa tài khoản.
        var temporaryLockout = services.GetRequiredService<IOptions<IdentityOptions>>().Value.Lockout.DefaultLockoutTimeSpan;
        if (user.LockoutEnd > DateTimeOffset.UtcNow + temporaryLockout)
        {
            context.Fail("Tài khoản đã bị khóa.");
        }
    }
}
