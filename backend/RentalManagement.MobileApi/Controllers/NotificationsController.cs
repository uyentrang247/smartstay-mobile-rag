using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Controllers;

[ApiController]
[Authorize]
[Route("api/notifications")]
public class NotificationsController(NotificationService notifications) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        return Ok(ApiResponse<object>.Ok(await notifications.ListAsync(user.UserId, cancellationToken)));
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> UnreadCount(CancellationToken cancellationToken)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        return Ok(ApiResponse<object>.Ok(new { count = await notifications.UnreadCountAsync(user.UserId, cancellationToken) }));
    }

    [HttpPatch("{id:long}/read")]
    public async Task<IActionResult> MarkRead(long id, CancellationToken cancellationToken)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        return await notifications.MarkReadAsync(user.UserId, id, cancellationToken)
            ? Ok(ApiResponse<object>.Ok(null))
            : NotFound(ApiResponse<object>.Fail("Không tìm thấy thông báo.", 404));
    }
}
