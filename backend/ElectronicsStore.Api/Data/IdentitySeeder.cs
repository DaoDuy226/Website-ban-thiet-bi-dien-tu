using ElectronicsStore.Api.Entities;
using Microsoft.AspNetCore.Identity;

namespace ElectronicsStore.Api.Data;

/// <summary>
/// Chạy một lần mỗi khi API khởi động: bảo đảm có role Admin/Customer và tài khoản admin đầu tiên.
/// Email/mật khẩu admin đọc từ mục "SeedAdmin" (đặt trong appsettings.Development.json, KHÔNG commit).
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
            foreach (var role in new[] { AppRoles.Admin, AppRoles.Customer })
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            var section = config.GetSection("SeedAdmin");
            var email = section["Email"];
            var password = section["Password"];
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning("Chưa cấu hình SeedAdmin:Email / SeedAdmin:Password nên bỏ qua bước tạo tài khoản admin.");
                return;
            }

            var admin = await userManager.FindByEmailAsync(email);
            if (admin is null)
            {
                admin = new AppUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FullName = section["FullName"] ?? "Quản trị viên"
                };

                var result = await userManager.CreateAsync(admin, password);
                if (!result.Succeeded)
                {
                    logger.LogError("Không tạo được tài khoản admin: {Errors}",
                        string.Join("; ", result.Errors.Select(e => e.Description)));
                    return;
                }
                logger.LogInformation("Đã tạo tài khoản admin {Email}.", email);
            }

            if (!await userManager.IsInRoleAsync(admin, AppRoles.Admin))
            {
                await userManager.AddToRoleAsync(admin, AppRoles.Admin);
            }
        }
        catch (Exception ex)
        {
            // Thường do chưa bật SQL Server hoặc chưa chạy "dotnet ef database update".
            logger.LogError(ex, "Seed tài khoản admin thất bại. Kiểm tra SQL Server và đã chạy migration chưa.");
        }
    }
}
