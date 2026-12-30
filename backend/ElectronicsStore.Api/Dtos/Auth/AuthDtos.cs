using System.ComponentModel.DataAnnotations;

namespace ElectronicsStore.Api.Dtos.Auth;

/// <summary>Dữ liệu gửi lên khi đăng ký tài khoản khách hàng.</summary>
public class RegisterRequest
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(100, ErrorMessage = "Họ tên tối đa 100 ký tự.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [StringLength(256, ErrorMessage = "Email tối đa 256 ký tự.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu cần từ 6 đến 100 ký tự.")]
    public string Password { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Số điện thoại không hợp lệ.")]
    [StringLength(20, ErrorMessage = "Số điện thoại tối đa 20 ký tự.")]
    public string? PhoneNumber { get; set; }
}

/// <summary>Dữ liệu gửi lên khi đăng nhập.</summary>
public class LoginRequest
{
    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [StringLength(256, ErrorMessage = "Email tối đa 256 ký tự.")]
    public string Email { get; set; } = string.Empty;

    // Bằng mức tối đa lúc đăng ký. Chặn chuỗi quá dài vì băm mật khẩu tốn CPU
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    [StringLength(100, ErrorMessage = "Mật khẩu tối đa 100 ký tự.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Thông tin tài khoản trả về cho front-end (không có mật khẩu).</summary>
public record UserDto(
    string Id,
    string Email,
    string FullName,
    string? PhoneNumber,
    IReadOnlyList<string> Roles,
    DateTime CreatedAt);

/// <summary>Kết quả đăng nhập: token để gửi kèm header "Authorization: Bearer ...".</summary>
public record AuthResponse(
    string AccessToken,
    string TokenType,
    DateTime ExpiresAt,
    UserDto User);
