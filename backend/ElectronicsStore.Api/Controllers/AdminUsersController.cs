using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Admin;
using ElectronicsStore.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Admin xem danh sách người dùng và gán/bỏ role Marketing. Chỉ Admin.</summary>
[ApiController]
[Route("api/admin/users")]
[Authorize(Roles = AppRoles.Admin)]
[Produces("application/json")]
public sealed class AdminUsersController(AppDbContext db, UserManager<AppUser> userManager) : ControllerBase
{
    /// <summary>Danh sách người dùng, tìm theo email/họ tên, lọc theo role, phân trang. Mới nhất lên đầu.</summary>
    [HttpGet]
    [ProducesResponseType<AdminUserListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminUserListResponse>> GetList([FromQuery] AdminUserQuery query, CancellationToken ct)
    {
        if (!AdminPaginationOffset.TryGetSkipOffset(query.Page, query.PageSize, out var offset))
            return InvalidField("page", "Pagination offset exceeds the supported range.");

        var users = db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Role))
        {
            var role = FindRoleName(query.Role);
            if (role is null)
            {
                return InvalidField("role", $"Role không hợp lệ. Chọn một trong: {string.Join(", ", AppRoles.All)}.");
            }
            var normalized = role.ToUpperInvariant();
            users = users.Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id
                && db.Roles.Any(r => r.Id == ur.RoleId && r.NormalizedName == normalized)));
        }

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var keyword = query.Q.Trim();
            var upper = keyword.ToUpperInvariant();
            users = users.Where(u => u.NormalizedEmail!.Contains(upper) || u.FullName.Contains(keyword));
        }

        var totalCount = await users.CountAsync(ct);

        var page = await users
            .OrderByDescending(u => u.CreatedAt)
            .ThenBy(u => u.Id)
            .Skip(offset)
            .Take(query.PageSize)
            .ToListAsync(ct);

        var ids = page.Select(u => u.Id).ToList();
        var roleRows = await (
                from ur in db.UserRoles
                join r in db.Roles on ur.RoleId equals r.Id
                where ids.Contains(ur.UserId)
                select new { ur.UserId, r.Name })
            .ToListAsync(ct);
        var rolesByUser = roleRows
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.Name!).Order().ToList());

        var items = page
            .Select(u => ToDto(u, rolesByUser.GetValueOrDefault(u.Id) ?? []))
            .ToList();

        return Ok(new AdminUserListResponse(query.Page, query.PageSize, totalCount, items));
    }

    /// <summary>
    /// Đặt lại role Customer/Marketing của người dùng. Ví dụ body: { "roles": ["Marketing"] }.
    /// Role Admin giữ nguyên. Role thay đổi thì token cũ của người dùng hết hiệu lực, họ phải đăng nhập lại.
    /// </summary>
    [HttpPut("{id}/roles")]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminUserDto>> UpdateRoles(string id, UpdateUserRolesRequest request)
    {
        var requested = new List<string>();
        foreach (var raw in request.Roles)
        {
            var role = FindRoleName(raw);
            if (role is null || !AppRoles.Assignable.Contains(role))
            {
                return InvalidField("roles",
                    $"Chỉ được gán role: {string.Join(", ", AppRoles.Assignable)}. Role Admin không đổi qua API này.");
            }
            if (!requested.Contains(role))
            {
                requested.Add(role);
            }
        }

        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return ApiProblem.Create(StatusCodes.Status404NotFound, "USER_NOT_FOUND", "Không tìm thấy người dùng.");
        }

        var current = await userManager.GetRolesAsync(user);
        var isAdmin = current.Contains(AppRoles.Admin);
        if (requested.Count == 0 && !isAdmin)
        {
            return InvalidField("roles", "Người dùng cần có ít nhất một role.");
        }

        var toRemove = current.Where(r => AppRoles.Assignable.Contains(r) && !requested.Contains(r)).ToList();
        var toAdd = requested.Where(r => !current.Contains(r)).ToList();

        // Gỡ và gán role trong một transaction: bước sau lỗi thì hoàn tác bước trước, tài khoản không bị mất hết role.
        // Thoát giữa chừng mà chưa Commit thì transaction tự hoàn tác.
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (toRemove.Count > 0)
        {
            var removed = await userManager.RemoveFromRolesAsync(user, toRemove);
            if (!removed.Succeeded)
            {
                return IdentityFailure(removed);
            }
        }
        if (toAdd.Count > 0)
        {
            var added = await userManager.AddToRolesAsync(user, toAdd);
            if (!added.Succeeded)
            {
                return IdentityFailure(added);
            }
        }
        if (toRemove.Count > 0 || toAdd.Count > 0)
        {
            // Đổi SecurityStamp để token cũ (mang role cũ) hết hiệu lực, xem TokenRevocation
            var stamped = await userManager.UpdateSecurityStampAsync(user);
            if (!stamped.Succeeded)
            {
                return IdentityFailure(stamped);
            }
        }
        await transaction.CommitAsync();

        var roles = (await userManager.GetRolesAsync(user)).Order().ToList();
        return Ok(ToDto(user, roles));
    }

    /// <summary>Đổi "marketing" thành "Marketing"... Trả null nếu không phải role có trong hệ thống.</summary>
    private static string? FindRoleName(string? value) =>
        AppRoles.All.FirstOrDefault(r => string.Equals(r, value?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static AdminUserDto ToDto(AppUser user, IReadOnlyList<string> roles) => new(
        user.Id,
        user.Email ?? string.Empty,
        user.FullName,
        user.PhoneNumber,
        roles,
        DateTime.SpecifyKind(user.CreatedAt, DateTimeKind.Utc), // SQL Server không lưu múi giờ, giá trị luôn là UTC
        user.LockoutEnd is { } end && end > DateTimeOffset.UtcNow);

    private static ObjectResult InvalidField(string field, string message) =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
            new Dictionary<string, string[]> { [field] = [message] });

    private static ObjectResult IdentityFailure(IdentityResult result) =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "ROLE_UPDATE_FAILED",
            string.Join(" ", result.Errors.Select(e => e.Description)));
}
