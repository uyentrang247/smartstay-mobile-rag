using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService authService) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<LoginResponseDto>>> Login(
        [FromBody] LoginRequest request,
        CancellationToken ct)
    {
        var result = await authService.LoginAsync(request, ct);
        return Ok(ApiResponse<LoginResponseDto>.Ok(result, "Đăng nhập thành công."));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<UserProfileDto>>> Me(CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        var profile = await authService.GetProfileAsync(user.UserId, ct);
        return Ok(ApiResponse<UserProfileDto>.Ok(profile));
    }

    [HttpPut("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<UserProfileDto>>> UpdateMe(
        [FromBody] UpdateProfileRequest request,
        CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        var profile = await authService.UpdateProfileAsync(user.UserId, request, ct);
        return Ok(ApiResponse<UserProfileDto>.Ok(profile, "Cập nhật hồ sơ thành công."));
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<object>>> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        await authService.ChangePasswordAsync(user.UserId, request, ct);
        return Ok(ApiResponse<object>.Ok(null, "Đổi mật khẩu thành công."));
    }
}
