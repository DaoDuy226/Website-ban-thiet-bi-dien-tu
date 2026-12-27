namespace ElectronicsStore.Api.Entities;

/// <summary>Tên các vai trò. Dùng trong [Authorize(Roles = AppRoles.Admin)].</summary>
public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Customer = "Customer";

    /// <summary>Nhân viên marketing: banner, flash sale, mã giảm giá, theo dõi khuyến mãi.</summary>
    public const string Marketing = "Marketing";

    /// <summary>Admin hoặc Marketing. Dùng: [Authorize(Roles = AppRoles.AdminOrMarketing)].</summary>
    public const string AdminOrMarketing = Admin + "," + Marketing;

    /// <summary>Tất cả role, seeder tạo khi khởi động.</summary>
    public static readonly string[] All = [Admin, Customer, Marketing];

    /// <summary>Các role Admin được gán/bỏ qua API /api/admin/users/{id}/roles. Role Admin không đổi qua API.</summary>
    public static readonly string[] Assignable = [Customer, Marketing];
}
