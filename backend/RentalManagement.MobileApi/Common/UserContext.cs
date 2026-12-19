using System.Security.Claims;

namespace RentalManagement.MobileApi.Common;

public class UserContext
{
    public long UserId { get; init; }
    public string Role { get; init; } = string.Empty;
    public long? LandlordId { get; init; }
    public bool IsAuthenticated { get; init; }

    public bool IsLandlord => IsAuthenticated && string.Equals(Role, UserRoles.Landlord, StringComparison.OrdinalIgnoreCase);
    public bool IsTenant => IsAuthenticated && string.Equals(Role, UserRoles.Tenant, StringComparison.OrdinalIgnoreCase);

    public static UserContext FromHttpContext(HttpContext context)
    {
        var principal = context.User;
        if (principal?.Identity?.IsAuthenticated != true)
            return new UserContext();

        var idStr = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var role = principal.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        var landlordStr = principal.FindFirstValue("landlord_id");

        long.TryParse(idStr, out var userId);
        long? landlordId = long.TryParse(landlordStr, out var lid) && lid > 0 ? lid : (string.Equals(role, UserRoles.Landlord, StringComparison.OrdinalIgnoreCase) && userId > 0 ? userId : null);

        return new UserContext
        {
            UserId = userId,
            Role = role,
            LandlordId = landlordId,
            IsAuthenticated = userId > 0
        };
    }
}
