using System.ComponentModel.DataAnnotations;

namespace RentalManagement.MobileApi.Models.DTOs;

public class LoginRequest
{
    [Required(ErrorMessage = "Vui lòng nhập số điện thoại hoặc email.")]
    public string Identifier { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    public string Password { get; set; } = string.Empty;
}

public class UpdateProfileRequest
{
    [Required(ErrorMessage = "Họ tên không được để trống.")]
    [MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email không được để trống.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [MaxLength(160)]
    public string Email { get; set; } = string.Empty;
}

public class ChangePasswordRequest
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại.")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    [MinLength(6, ErrorMessage = "Mật khẩu mới phải có ít nhất 6 ký tự.")]
    public string NewPassword { get; set; } = string.Empty;
}

public record UserProfileDto(
    long Id,
    string FullName,
    string Phone,
    string Email,
    string Role,
    long? LandlordId,
    bool ActiveContract);

public record LoginResponseDto(
    string Token,
    string AccessToken,
    string Role,
    bool ActiveContract,
    bool HasActiveContract,
    UserProfileDto User);
