namespace ElectronicsStore.Api.Entities;

/// <summary>Tên các vai trò. Dùng trong [Authorize(Roles = AppRoles.Admin)].</summary>
public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Customer = "Customer";
}
