using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Controllers;

[ApiController]
[Route("api/hostels")]
public class HostelsController(HostelService hostelService) : ControllerBase
{
    [HttpGet("landmarks")]
    [AllowAnonymous]
    public async Task<IActionResult> GetLandmarks(CancellationToken ct)
    {
        var data = await hostelService.GetLandmarksAsync(ct);
        return Ok(ApiResponse<object>.Ok(data));
    }

    [HttpGet("nearby")]
    [AllowAnonymous]
    public async Task<IActionResult> GetNearby(
        [FromQuery] double lat = 13.7590,
        [FromQuery] double lng = 109.2190,
        [FromQuery] double radiusKm = 3,
        CancellationToken ct = default)
    {
        var data = await hostelService.GetNearbyHostelsAsync(lat, lng, radiusKm, ct);
        return Ok(ApiResponse<object>.Ok(data));
    }

    [HttpGet("my")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> GetMyHostel(CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null)
            return Forbid();

        var hostel = await hostelService.GetMyHostelAsync(user.LandlordId.Value, ct);
        return hostel is null
            ? NotFound(ApiResponse<object>.Fail("Không tìm thấy khu trọ.", 404))
            : Ok(ApiResponse<object>.Ok(hostel));
    }

    [HttpPut("my")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> UpdateMyHostel([FromBody] UpdateHostelRequest req, CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null)
            return Forbid();

        try
        {
            var updated = await hostelService.UpdateMyHostelAsync(user.LandlordId.Value, req, ct);
            return updated is null
                ? NotFound(ApiResponse<object>.Fail("Không tìm thấy khu trọ.", 404))
                : Ok(ApiResponse<object>.Ok(updated, "Cập nhật thông tin khu trọ thành công."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message, 400));
        }
    }

    [HttpPut("{id:long}")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> UpdateHostelById(long id, [FromBody] UpdateHostelRequest req, CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null)
            return Forbid();

        var (data, error, statusCode) = await hostelService.UpdateHostelByIdAsync(user.LandlordId.Value, id, req, ct);
        return error is not null
            ? StatusCode(statusCode, ApiResponse<object>.Fail(error, statusCode))
            : Ok(ApiResponse<object>.Ok(data, "Cập nhật thông tin khu trọ thành công."));
    }

    [HttpDelete("{id:long}")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> DeleteHostelById(long id, CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null)
            return Forbid();

        var (_, error, statusCode) = await hostelService.DeleteHostelByIdAsync(user.LandlordId.Value, id, ct);
        return error is not null
            ? StatusCode(statusCode, ApiResponse<object>.Fail(error, statusCode))
            : Ok(ApiResponse<object>.Ok(null, "Xóa khu trọ thành công."));
    }
}