using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.Landlord)]
[Route("api/meter-readings")]
public class MeterReadingsController(MeterService meterService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetMonthlyBoard(
        [FromQuery] int? year,
        [FromQuery] int? month,
        CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null)
            return Forbid();

        var now = DateTime.UtcNow;
        var targetYear = year ?? now.Year;
        var targetMonth = month ?? now.Month;

        var items = await meterService.GetMonthlyBoardAsync(user.LandlordId.Value, targetYear, targetMonth, ct);
        return Ok(ApiResponse<object>.Ok(items));
    }

    [HttpPost]
    public async Task<IActionResult> Upsert([FromBody] UpsertMeterReadingRequest request, CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null)
            return Forbid();

        try
        {
            var result = await meterService.UpsertReadingAsync(user.LandlordId.Value, request, ct);
            var message = result.InvoiceRecalculated
                ? "Đã cập nhật chỉ số điện nước và tự động tính lại hóa đơn chưa thu."
                : "Lưu chỉ số điện nước thành công.";
            return Ok(ApiResponse<object>.Ok(result, message));
        }
        catch (BillingForbiddenException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message, 403));
        }
    }
}