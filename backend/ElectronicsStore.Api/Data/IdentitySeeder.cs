using ElectronicsStore.Api.Entities;
using Microsoft.AspNetCore.Identity;

namespace ElectronicsStore.Api.Data;

/// <summary>
/// Chạy một lần mỗi khi API khởi động: bảo đảm có role Admin/Customer/Marketing,
/// tài khoản admin đầu tiên và một tài khoản marketing mẫu.
/// Email/mật khẩu đọc từ mục "SeedAdmin" và "SeedMarketing" (đặt trong appsettings.Development.json, KHÔNG commit).
/// </summary>
public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(IdentitySeeder));
        var config = provider.GetRequiredService<IConfiguration>();
        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = provider.GetRequiredService<UserManager<AppUser>>();

        try
        {
            foreach (var role in AppRoles.All)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            await SeedUserAsync(userManager, logger, config.GetSection("SeedAdmin"), AppRoles.Admin, "Quản trị viên");
            await SeedUserAsync(userManager, logger, config.GetSection("SeedMarketing"), AppRoles.Marketing, "Nhân viên marketing");
        }
        catch (Exception ex)
        {
            // Thường do chưa bật SQL Server hoặc chưa chạy "dotnet ef database update".
            logger.LogError(ex, "Seed role/tài khoản mẫu thất bại. Kiểm tra SQL Server và đã chạy migration chưa.");
        }
    }

    /// <summary>Tạo tài khoản từ mục cấu hình (Email, Password, FullName) nếu chưa có, rồi gán role.</summary>
    private static async Task SeedUserAsync(
        UserManager<AppUser> userManager, ILogger logger, IConfigurationSection section, string role, string defaultName)
    {
        var email = section["Email"];
        var password = section["Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Chưa cấu hình {Section}:Email / {Section}:Password nên bỏ qua bước tạo tài khoản {Role}.",
                section.Key, section.Key, role);
            return;
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new AppUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = section["FullName"] ?? defaultName
            };

            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                logger.LogError("Không tạo được tài khoản {Role}: {Errors}", role,
                    string.Join("; ", result.Errors.Select(e => e.Description)));
                return;
            }
            logger.LogInformation("Đã tạo tài khoản {Role} {Email}.", role, email);
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }
    }
}
