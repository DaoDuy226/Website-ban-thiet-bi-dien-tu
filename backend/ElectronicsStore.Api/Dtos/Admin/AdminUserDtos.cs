using System.ComponentModel.DataAnnotations;

namespace ElectronicsStore.Api.Dtos.Admin;

/// <summary>Tham số lọc danh sách người dùng cho Admin.</summary>
public sealed class AdminUserQuery
{
    [Range(1, int.MaxValue, ErrorMessage = "Trang phải từ 1 trở lên.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "Số dòng mỗi trang từ 1 đến 100.")]
    public int PageSize { get; set; } = 20;

    /// <summary>Tìm theo email hoặc họ tên (một phần cũng được).</summary>
    [StringLength(256)]
    public string? Q { get; set; }

    /// <summary>Lọc theo role: Admin, Customer, Marketing.</summary>
    public string? Role { get; set; }
}

/// <summary>Một dòng trong bảng người dùng admin.</summary>
public record AdminUserDto(
    string Id,
    string Email,
    string FullName,
    string? PhoneNumber,
    IReadOnlyList<string> Roles,
    DateTime CreatedAt,
    bool IsLockedOut);

public record AdminUserListResponse(int Page, int PageSize, int TotalCount, IReadOnlyList<AdminUserDto> Items);

/// <summary>
/// Danh sách role mới của người dùng, chỉ gồm Customer và/hoặc Marketing.
/// Role Admin không đổi qua API này (user đang là Admin vẫn giữ Admin).
/// </summary>
public sealed class UpdateUserRolesRequest
{
    [Required(ErrorMessage = "Vui lòng gửi danh sách role.")]
    public List<string> Roles { get; set; } = [];
}
