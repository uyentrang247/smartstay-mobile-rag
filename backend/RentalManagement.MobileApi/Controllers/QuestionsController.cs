using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Rag.Models;
using RentalManagement.MobileApi.Rag.Services;

namespace RentalManagement.MobileApi.Controllers;

/// <summary>
/// Chatbot AI Hybrid RAG dành riêng cho Khách thuê (TENANT) đang có hợp đồng ACTIVE.
/// ActiveContractMiddleware đã chặn sớm các tài khoản đã kết thúc hợp đồng (403).
/// </summary>
[ApiController]
[Authorize(Roles = UserRoles.Tenant)]
[Route("api/rag")]
public class QuestionsController(RagAskService ragAskService) : ControllerBase
{
    /// <summary>
    /// Chatbot đa nguồn tư vấn tìm phòng công khai cho Khách vãng lai (Guest) hoặc Khách chưa có HĐ.
    /// Kết hợp dữ liệu khu trọ/phòng trống (SQLite) + nội quy công khai (Hybrid RAG).
    /// </summary>
    [AllowAnonymous]
    [HttpPost("guest/ask")]
    public async Task<ActionResult<ApiResponse<AskQuestionResponse>>> AskGuest(
        [FromBody] AskQuestionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ragAskService.AskGuestAsync(request, cancellationToken);
        return Ok(ApiResponse<AskQuestionResponse>.Ok(result));
    }

    [HttpPost("ask")]
    public async Task<ActionResult<ApiResponse<AskQuestionResponse>>> Ask(
        [FromBody] AskQuestionRequest request,
        CancellationToken cancellationToken)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        if (!user.IsTenant)
            throw new UnauthorizedAccessException("Chỉ Khách thuê hợp lệ mới được sử dụng trợ lý AI.");

        var result = await ragAskService.AskAsync(user.UserId, request, cancellationToken);
        return Ok(ApiResponse<AskQuestionResponse>.Ok(result));
    }

    [HttpGet("history")]
    public async Task<ActionResult<ApiResponse<List<ChatHistoryItemDto>>>> GetHistory(
        [FromQuery] int limit = 30,
        CancellationToken cancellationToken = default)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        var items = await ragAskService.GetHistoryAsync(user.UserId, limit, cancellationToken);
        return Ok(ApiResponse<List<ChatHistoryItemDto>>.Ok(items));
    }

    [HttpDelete("history")]
    public async Task<ActionResult<ApiResponse<object>>> ClearHistory(CancellationToken cancellationToken)
    {
        var user = UserContext.FromHttpContext(HttpContext);
        var deleted = await ragAskService.ClearHistoryAsync(user.UserId, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { deleted }, "Đã xóa lịch sử trò chuyện."));
    }
}
