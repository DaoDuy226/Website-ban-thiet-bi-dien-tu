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
                    var created = await roleManager.CreateAsync(new IdentityRole(role));
                    if (!created.Succeeded)
                    {
                        logger.LogError("Không tạo được role {Role}: {Errors}", role, Describe(created));
                    }
                }
            }

            var db = provider.GetRequiredService<AppDbContext>();
            await SeedUserAsync(db, userManager, logger, config.GetSection("SeedAdmin"), AppRoles.Admin, "Quản trị viên");
            await SeedUserAsync(db, userManager, logger, config.GetSection("SeedMarketing"), AppRoles.Marketing, "Nhân viên marketing");
        }
        catch (Exception ex)
        {
            // Thường do chưa bật SQL Server hoặc chưa chạy "dotnet ef database update".
            logger.LogError(ex, "Seed role/tài khoản mẫu thất bại. Kiểm tra SQL Server và đã chạy migration chưa.");
        }
    }

    /// <summary>
    /// Tạo tài khoản từ mục cấu hình (Email, Password, FullName) kèm role nếu email chưa có.
    /// Email đã có tài khoản thì KHÔNG tự nâng quyền, vì có thể là tài khoản khách tự đăng ký.
    /// Muốn cấp quyền cho tài khoản đó thì đặt GrantToExistingUser = true trong mục cấu hình.
    /// </summary>
    private static async Task SeedUserAsync(
        AppDbContext db, UserManager<AppUser> userManager, ILogger logger, IConfigurationSection section,
        string role, string defaultName)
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
        if (user is not null)
        {
            if (await userManager.IsInRoleAsync(user, role))
            {
                return;
            }
            if (!section.GetValue("GrantToExistingUser", false))
            {
                logger.LogWarning(
                    "Tài khoản {Email} đã có nhưng không có role {Role}. Đặt {Section}:GrantToExistingUser = true nếu muốn cấp role này.",
                    email, role, section.Key);
                return;
            }

            var granted = await userManager.AddToRoleAsync(user, role);
            if (granted.Succeeded)
            {
                logger.LogInformation("Đã cấp role {Role} cho tài khoản {Email}.", role, email);
            }
            else
            {
                logger.LogError("Không cấp được role {Role} cho {Email}: {Errors}", role, email, Describe(granted));
            }
            return;
        }

        user = new AppUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = section["FullName"] ?? defaultName
        };

        // Tạo tài khoản và gán role cùng thành công hoặc cùng hoàn tác
        await using var transaction = await db.Database.BeginTransactionAsync();
        var result = await userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            result = await userManager.AddToRoleAsync(user, role);
        }
        if (!result.Succeeded)
        {
            logger.LogError("Không tạo được tài khoản {Role}: {Errors}", role, Describe(result));
            return;
        }
        await transaction.CommitAsync();
        logger.LogInformation("Đã tạo tài khoản {Role} {Email}.", role, email);
    }

    private static string Describe(IdentityResult result) => string.Join("; ", result.Errors.Select(e => e.Description));
}
