using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Controllers;

/// <summary>Phiếu báo hỏng. Khách hết HĐ đã bị ActiveContractMiddleware chặn từ trước.</summary>
[ApiController]
[Authorize]
[ContractForbiddenFilter]
[Route("api/maintenance-tickets")]
public class MaintenanceTicketsController(MaintenanceService maintenance) : ControllerBase
{
    private const long MaxUploadSize = MaintenanceService.MaxImages * PrivateImageStorage.MaxFileSize + 1024 * 1024;

    private UserContext CurrentUser => UserContext.FromHttpContext(HttpContext);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, CancellationToken ct) =>
        Ok(ApiResponse<object>.Ok(await maintenance.ListAsync(CurrentUser, status, ct)));

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Detail(long id, CancellationToken ct) =>
        Ok(ApiResponse<object>.Ok(await maintenance.GetDetailAsync(CurrentUser, id, ct)));

    [HttpGet("{id:long}/images/{imageId:long}")]
    public async Task<IActionResult> Image(long id, long imageId, CancellationToken ct)
    {
        var (content, contentType) = await maintenance.OpenImageAsync(CurrentUser, id, imageId, ct);
        Response.Headers.CacheControl = "no-store";
        return File(content, contentType);
    }

    [HttpPost]
    [Authorize(Roles = UserRoles.Tenant)]
    [RequestSizeLimit(MaxUploadSize)]
    public async Task<IActionResult> Create([FromForm] CreateMaintenanceRequest request, CancellationToken ct)
    {
        var id = await maintenance.CreateAsync(CurrentUser.UserId, request, ct);
        return StatusCode(201, ApiResponse<object>.Ok(new { id }, "Đã gửi báo hỏng.", 201));
    }

    [HttpPost("{id:long}/cancel")]
    [Authorize(Roles = UserRoles.Tenant)]
    public async Task<IActionResult> Cancel(long id, CancellationToken ct)
    {
        await maintenance.CancelAsync(CurrentUser, id, ct);
        return Ok(ApiResponse<object>.Ok(null, "Đã hủy phiếu."));
    }

    [HttpPost("{id:long}/accept")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> Accept(long id, CancellationToken ct)
    {
        await maintenance.AcceptAsync(CurrentUser, id, ct);
        return Ok(ApiResponse<object>.Ok(null, "Đã tiếp nhận phiếu."));
    }

    [HttpPost("{id:long}/complete")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> Complete(long id, CompleteMaintenanceRequest request, CancellationToken ct)
    {
        await maintenance.CompleteAsync(CurrentUser, id, request.Note, ct);
        return Ok(ApiResponse<object>.Ok(null, "Đã hoàn tất phiếu."));
    }
}
