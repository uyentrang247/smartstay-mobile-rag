using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Controllers;

[ApiController]
[Route("api/rooms")]
public class RoomsController(RoomService roomService) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Search(
        [FromQuery] long? hostelId,
        [FromQuery] string? status,
        [FromQuery] decimal? minRent,
        [FromQuery] decimal? maxRent,
        [FromQuery] int? floor,
        [FromQuery] int? minCapacity,
        CancellationToken ct)
    {
        var data = await roomService.SearchRoomsAsync(hostelId, status, minRent, maxRent, floor, minCapacity, ct);
        return Ok(ApiResponse<object>.Ok(data));
    }

    [HttpGet("{id:long}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetDetail(long id, CancellationToken ct)
    {
        var room = await roomService.GetRoomDetailAsync(id, ct);
        return room is null
            ? NotFound(ApiResponse<object>.Fail("Không tìm thấy phòng.", 404))
            : Ok(ApiResponse<object>.Ok(room));
    }

    [HttpGet("my")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> GetMyRooms(
        [FromQuery] string? status = null,
        [FromQuery] int? floor = null,
        [FromQuery] string? q = null,
        CancellationToken ct = default)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null) return Forbid();

        var data = await roomService.GetMyRoomsAsync(user.LandlordId.Value, status, floor, q, ct);
        return Ok(ApiResponse<object>.Ok(data));
    }

    [HttpPost]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> Create([FromBody] UpsertRoomRequest req, CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null) return Forbid();

        var (data, error, statusCode) = await roomService.CreateRoomAsync(user.LandlordId.Value, req, ct);
        return error is not null
            ? StatusCode(statusCode, ApiResponse<object>.Fail(error, statusCode))
            : StatusCode(201, ApiResponse<object>.Ok(data, "Thêm phòng thành công.", 201));
    }

    [HttpPut("{id:long}")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> Update(long id, [FromBody] UpsertRoomRequest req, CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null) return Forbid();

        var (data, error, statusCode) = await roomService.UpdateRoomAsync(user.LandlordId.Value, id, req, ct);
        return error is not null
            ? StatusCode(statusCode, ApiResponse<object>.Fail(error, statusCode))
            : Ok(ApiResponse<object>.Ok(data, "Cập nhật phòng thành công."));
    }

    [HttpPatch("{id:long}/status")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> UpdateStatus(long id, [FromBody] UpdateRoomStatusRequest req, CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null) return Forbid();

        var (data, error, statusCode) = await roomService.UpdateRoomStatusAsync(user.LandlordId.Value, id, req.Status, ct);
        return error is not null
            ? StatusCode(statusCode, ApiResponse<object>.Fail(error, statusCode))
            : Ok(ApiResponse<object>.Ok(data, "Đổi trạng thái phòng thành công."));
    }

    [HttpDelete("{id:long}")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null) return Forbid();

        var (_, error, statusCode) = await roomService.DeleteRoomAsync(user.LandlordId.Value, id, ct);
        return error is not null
            ? StatusCode(statusCode, ApiResponse<object>.Fail(error, statusCode))
            : Ok(ApiResponse<object>.Ok(null, "Xóa phòng thành công."));
    }

    [HttpPost("{id:long}/images")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> UploadImages(long id, [FromForm] List<IFormFile> files, CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null) return Forbid();

        var (data, error, statusCode) = await roomService.UploadRoomImagesAsync(user.LandlordId.Value, id, files, ct);
        return error is not null
            ? StatusCode(statusCode, ApiResponse<object>.Fail(error, statusCode))
            : Ok(ApiResponse<object>.Ok(data, "Tải ảnh phòng thành công."));
    }

    [HttpDelete("{id:long}/images/{imageId:long}")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> DeleteImage(long id, long imageId, CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null) return Forbid();

        var (_, error, statusCode) = await roomService.DeleteRoomImageAsync(user.LandlordId.Value, id, imageId, ct);
        return error is not null
            ? StatusCode(statusCode, ApiResponse<object>.Fail(error, statusCode))
            : Ok(ApiResponse<object>.Ok(null, "Xóa ảnh phòng thành công."));
    }
}
