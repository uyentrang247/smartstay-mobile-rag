using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Controllers;

/// <summary>
/// Hợp đồng và người ở ghép. Chủ trọ quản lý HĐ của mình, khách thuê chỉ được xem HĐ đang hiệu lực
/// (ActiveContractMiddleware đã chặn khách hết HĐ từ trước).
/// </summary>
[ApiController]
[Authorize]
[ContractForbiddenFilter]
[Route("api/contracts")]
public class ContractsController(ContractService contracts) : ControllerBase
{
    private const long MaxUploadSize = 2 * CccdStorageService.MaxFileSize + 1024 * 1024;

    private UserContext CurrentUser => UserContext.FromHttpContext(HttpContext);
    private long LandlordId => CurrentUser.LandlordId ?? 0;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, CancellationToken ct) =>
        Ok(ApiResponse<object>.Ok(await contracts.ListAsync(CurrentUser, status, ct)));

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Detail(long id, CancellationToken ct) =>
        Ok(ApiResponse<object>.Ok(await contracts.GetDetailAsync(CurrentUser, id, ct)));

    [HttpGet("available-rooms")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> AvailableRooms(CancellationToken ct) =>
        Ok(ApiResponse<object>.Ok(await contracts.ListAvailableRoomsAsync(LandlordId, ct)));

    [HttpPost]
    [Authorize(Roles = UserRoles.Landlord)]
    [RequestSizeLimit(MaxUploadSize)]
    public async Task<IActionResult> Create([FromForm] CreateContractRequest request, CancellationToken ct)
    {
        var result = await contracts.CreateAsync(LandlordId, request, ct);
        return StatusCode(201, ApiResponse<object>.Ok(result, "Đã tạo hợp đồng.", 201));
    }

    [HttpPost("{id:long}/extend")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> Extend(long id, ExtendContractRequest request, CancellationToken ct)
    {
        await contracts.ExtendAsync(LandlordId, id, request.Months, ct);
        return Ok(ApiResponse<object>.Ok(null, "Đã gia hạn hợp đồng."));
    }

    /// <summary>Còn nợ mà chưa xác nhận thì trả 409 kèm số hóa đơn và tổng nợ để app hiện cảnh báo.</summary>
    [HttpPost("{id:long}/end")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> End(long id, EndContractRequest request, CancellationToken ct)
    {
        var result = await contracts.EndAsync(LandlordId, id, request.ConfirmUnpaid, ct);
        if (result.Ended)
            return Ok(ApiResponse<object>.Ok(result, "Đã kết thúc hợp đồng."));
        return Conflict(new ApiResponse<object>
        {
            Success = false, StatusCode = 409, Data = result,
            Message = $"Khách còn {result.UnpaidCount} hóa đơn chưa thu."
        });
    }

    [HttpPost("{id:long}/members")]
    [Authorize(Roles = UserRoles.Landlord)]
    [RequestSizeLimit(MaxUploadSize)]
    public async Task<IActionResult> AddMember(long id, [FromForm] AddMemberRequest request, CancellationToken ct)
    {
        var member = await contracts.AddMemberAsync(CurrentUser, id, request, ct);
        return StatusCode(201, ApiResponse<object>.Ok(member, "Đã thêm người ở ghép.", 201));
    }

    [HttpDelete("{id:long}/members/{memberId:long}")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> RemoveMember(long id, long memberId, CancellationToken ct)
    {
        await contracts.RemoveMemberAsync(LandlordId, id, memberId, ct);
        return Ok(ApiResponse<object>.Ok(null, "Đã xóa người ở ghép."));
    }

    [HttpGet("{id:long}/cccd/{side:regex(^(front|back)$)}")]
    public async Task<IActionResult> TenantImage(long id, string side, CancellationToken ct) =>
        PrivateImage(await contracts.OpenTenantImageAsync(CurrentUser, id, side == "front", ct));

    [HttpGet("{id:long}/members/{memberId:long}/cccd/{side:regex(^(front|back)$)}")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> MemberImage(long id, long memberId, string side, CancellationToken ct) =>
        PrivateImage(await contracts.OpenMemberImageAsync(CurrentUser, id, memberId, side == "front", ct));

    private FileStreamResult PrivateImage((Stream Content, string ContentType) image)
    {
        Response.Headers.CacheControl = "no-store";
        return File(image.Content, image.ContentType);
    }
}

/// <summary>Đổi ContractForbiddenException thành JSON 403 theo khung ApiResponse chung.</summary>
public sealed class ContractForbiddenFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not ContractForbiddenException ex) return;
        context.Result = new ObjectResult(ApiResponse<object>.Fail(ex.Message, 403)) { StatusCode = 403 };
        context.ExceptionHandled = true;
    }
}
