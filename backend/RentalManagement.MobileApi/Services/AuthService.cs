using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Models.Entities;

namespace RentalManagement.MobileApi.Services;

public class AuthService(
    AppDbContext db,
    JwtSettings jwtSettings,
    IHostEnvironment environment)
{
    public async Task<LoginResponseDto> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var identifier = (request.Identifier ?? string.Empty).Trim();
        var password = request.Password ?? string.Empty;
        if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrEmpty(password))
            throw new ArgumentException("Vui lòng nhập đầy đủ tài khoản và mật khẩu.");

        var lower = identifier.ToLowerInvariant();
        var user = await db.Users
            .FirstOrDefaultAsync(
                u => !u.IsDeleted && (u.Phone == identifier || u.Email.ToLower() == lower),
                ct);

        if (user is null || !VerifyPasswordSafe(password, user.PasswordHash))
            throw new UnauthorizedAccessException("Sai tài khoản hoặc mật khẩu.");

        var activeContract = await HasActiveContractAsync(user, ct);
        var token = GenerateJwt(user);
        var profile = ToProfile(user, activeContract);

        return new LoginResponseDto(
            Token: token,
            AccessToken: token,
            Role: user.Role,
            ActiveContract: activeContract,
            HasActiveContract: activeContract,
            User: profile);
    }

    public async Task<UserProfileDto> GetProfileAsync(long userId, CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy tài khoản.");

        var activeContract = await HasActiveContractAsync(user, ct);
        return ToProfile(user, activeContract);
    }

    public async Task<UserProfileDto> UpdateProfileAsync(
        long userId,
        UpdateProfileRequest request,
        CancellationToken ct = default)
    {
        var user = await db.Users
            .FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy tài khoản.");

        var email = request.Email.Trim();
        var emailTaken = await db.Users.AnyAsync(
            u => u.Id != userId && !u.IsDeleted && u.Email.ToLower() == email.ToLower(),
            ct);
        if (emailTaken)
            throw new InvalidOperationException("Email này đã được sử dụng bởi tài khoản khác.");

        user.FullName = request.FullName.Trim();
        user.Email = email;
        user.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        var activeContract = await HasActiveContractAsync(user, ct);
        return ToProfile(user, activeContract);
    }

    public async Task ChangePasswordAsync(
        long userId,
        ChangePasswordRequest request,
        CancellationToken ct = default)
    {
        var user = await db.Users
            .FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy tài khoản.");

        if (!VerifyPasswordSafe(request.CurrentPassword, user.PasswordHash))
            throw new ArgumentException("Mật khẩu hiện tại không đúng.");

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 6)
            throw new ArgumentException("Mật khẩu mới phải có ít nhất 6 ký tự.");

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    private async Task<bool> HasActiveContractAsync(User user, CancellationToken ct)
    {
        if (!string.Equals(user.Role, UserRoles.Tenant, StringComparison.OrdinalIgnoreCase))
            return false;

        return await db.TenancyContracts.AsNoTracking()
            .AnyAsync(
                c => c.TenantId == user.Id && c.Status == ContractStatuses.Active && !c.IsDeleted,
                ct);
    }

    private string GenerateJwt(User user)
    {
        var landlordId = string.Equals(user.Role, UserRoles.Landlord, StringComparison.OrdinalIgnoreCase)
            ? user.Id
            : (user.LandlordId ?? 0);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Role, user.Role),
            new(ClaimTypes.Name, user.FullName),
            new("landlord_id", landlordId.ToString())
        };

        var creds = new SigningCredentials(
            jwtSettings.CreateSecurityKey(environment),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: jwtSettings.Issuer,
            audience: jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddDays(Math.Clamp(jwtSettings.ExpireDays, 1, 30)),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static bool VerifyPasswordSafe(string plainPassword, string? hash)
    {
        if (string.IsNullOrWhiteSpace(hash) || !hash.StartsWith("$2", StringComparison.Ordinal))
            return false;

        try
        {
            return BCrypt.Net.BCrypt.Verify(plainPassword, hash);
        }
        catch
        {
            return false;
        }
    }

    private static UserProfileDto ToProfile(User user, bool activeContract) => new(
        user.Id,
        user.FullName,
        user.Phone,
        user.Email,
        user.Role,
        user.LandlordId,
        activeContract);
}
