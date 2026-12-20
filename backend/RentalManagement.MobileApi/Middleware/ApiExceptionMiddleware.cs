using System.Text.Json;
using RentalManagement.MobileApi.Common;

namespace RentalManagement.MobileApi.Middleware;

public class ApiExceptionMiddleware(
    RequestDelegate next,
    ILogger<ApiExceptionMiddleware> logger,
    IHostEnvironment environment)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            if (context.Response.HasStarted)
            {
                logger.LogWarning(ex, "Response already started; cannot write standardized error payload for {Path}", context.Request.Path);
                throw;
            }

            var (statusCode, message) = MapException(ex);
            if (statusCode >= 500)
                logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
            else
                logger.LogWarning(ex, "Handled {StatusCode} exception on {Method} {Path}", statusCode, context.Request.Method, context.Request.Path);

            context.Response.Clear();
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json; charset=utf-8";

            var payload = ApiResponse<object>.Fail(message, statusCode);
            await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOptions));
        }
    }

    private (int StatusCode, string Message) MapException(Exception ex) => ex switch
    {
        ArgumentException => (StatusCodes.Status400BadRequest, ex.Message),
        UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, string.IsNullOrWhiteSpace(ex.Message) ? "Chưa xác thực hoặc không có quyền truy cập." : ex.Message),
        KeyNotFoundException => (StatusCodes.Status404NotFound, string.IsNullOrWhiteSpace(ex.Message) ? "Không tìm thấy dữ liệu yêu cầu." : ex.Message),
        InvalidOperationException => (StatusCodes.Status409Conflict, ex.Message),
        _ => (StatusCodes.Status500InternalServerError, environment.IsDevelopment()
            ? $"Lỗi hệ thống: {ex.Message}"
            : "Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau.")
    };
}
