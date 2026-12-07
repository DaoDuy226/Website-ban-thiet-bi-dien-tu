using Microsoft.AspNetCore.Identity;

namespace ElectronicsStore.Api.Entities;

/// <summary>Tài khoản người dùng (khách hàng hoặc admin). Kế thừa IdentityUser nên đã có Email, PasswordHash, PhoneNumber...</summary>
public class AppUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Cart? Cart { get; set; }
    public ICollection<Order> Orders { get; set; } = [];
}
