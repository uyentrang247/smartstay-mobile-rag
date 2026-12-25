using System.Text.Json;
using RentalManagement.MobileApi.Common;

namespace RentalManagement.MobileApi.Middleware;

/// <summary>
/// Chặn TENANT đã kết thúc hợp đồng truy cập các route riêng tư (hợp đồng, hóa đơn, báo hỏng, thông báo, chatbot RAG),
/// nhưng vẫn cho phép xem thông tin công khai (khu trọ, phòng trống) và quản lý tài khoản cá nhân (/api/auth/me).
/// </summary>
public class ActiveContractMiddleware(RequestDelegate next)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly string[] AllowedPathPrefixes =
    [
        "/api/health",
        "/api/hostels",
        "/api/rooms",
        "/api/rag/guest",
        "/api/auth/login",
        "/api/auth/me",
        "/api/auth/change-password",
        "/swagger",
        "/uploads"
    ];

    public async Task InvokeAsync(HttpContext context, IActiveContractChecker contractChecker)
    {
        var user = UserContext.FromHttpContext(context);
        if (!user.IsTenant)
        {
            await next(context);
            return;
        }

        var path = context.Request.Path.Value ?? string.Empty;
        if (IsAllowedWithoutActiveContract(path))
        {
            await next(context);
            return;
        }

        var hasActiveContract = await contractChecker.HasActiveContractAsync(user.UserId, context.RequestAborted);
        if (hasActiveContract)
        {
            await next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/json; charset=utf-8";
        var payload = ApiResponse<object>.Fail(
            "Hợp đồng thuê của bạn đã kết thúc. Bạn vẫn có thể xem bản đồ khu trọ, tìm phòng trống và quản lý hồ sơ cá nhân.",
            StatusCodes.Status403Forbidden);
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOptions));
    }

    private static bool IsAllowedWithoutActiveContract(string path)
    {
        foreach (var prefix in AllowedPathPrefixes)
        {
            if (path.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
