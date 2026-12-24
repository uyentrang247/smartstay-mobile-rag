using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Controllers;

[ApiController]
[Authorize]
[Route("api/invoices")]
public class InvoicesController(InvoiceService invoiceService, VietQrService vietQrService) : ControllerBase
{
    [HttpGet("banks")]
    public IActionResult GetSupportedBanks() =>
        Ok(ApiResponse<object>.Ok(vietQrService.GetSupportedBanks()));

    [HttpGet("bank-account")]
    [Authorize(Roles = UserRoles.Landlord)]
    public IActionResult GetMyBankAccount()
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null)
            return Forbid();

        var account = vietQrService.GetBankAccount(user.LandlordId.Value);
        return Ok(ApiResponse<object>.Ok(account));
    }

    [HttpPut("bank-account")]
    [Authorize(Roles = UserRoles.Landlord)]
    public IActionResult SaveMyBankAccount([FromBody] UpdateBankAccountRequest request)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null)
            return Forbid();

        var saved = vietQrService.SaveBankAccount(user.LandlordId.Value, request);
        return Ok(ApiResponse<object>.Ok(saved, "Cập nhật tài khoản ngân hàng thành công."));
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int? year,
        [FromQuery] int? month,
        [FromQuery] string? status,
        CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        var items = await invoiceService.ListAsync(user, year, month, status, ct);
        return Ok(ApiResponse<object>.Ok(items));
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetDetail(long id, CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        try
        {
            var detail = await invoiceService.GetDetailAsync(user, id, ct);
            return Ok(ApiResponse<object>.Ok(detail));
        }
        catch (BillingForbiddenException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message, 403));
        }
    }

    [HttpPost]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> GenerateSingle([FromBody] GenerateInvoiceRequest request, CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null)
            return Forbid();

        try
        {
            var detail = await invoiceService.GenerateSingleAsync(user.LandlordId.Value, request, ct);
            return StatusCode(StatusCodes.Status201Created, ApiResponse<object>.Ok(detail, "Xuất hóa đơn thành công.", 201));
        }
        catch (BillingForbiddenException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message, 403));
        }
    }

    [HttpPost("batch")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> GenerateBatch([FromBody] GenerateBatchInvoicesRequest request, CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null)
            return Forbid();

        var result = await invoiceService.GenerateBatchAsync(user.LandlordId.Value, request, ct);
        return Ok(ApiResponse<object>.Ok(result, $"Đã xuất {result.CreatedCount} hóa đơn."));
    }

    [HttpPatch("{id:long}/pay")]
    [Authorize(Roles = UserRoles.Landlord)]
    public async Task<IActionResult> MarkPaid(long id, CancellationToken ct)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (user.LandlordId is null)
            return Forbid();

        try
        {
            var detail = await invoiceService.MarkPaidAsync(user.LandlordId.Value, id, ct);
            return Ok(ApiResponse<object>.Ok(detail, "Đã xác nhận thanh toán hóa đơn."));
        }
        catch (BillingForbiddenException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message, 403));
        }
    }
}