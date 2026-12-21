using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Rag.Models;
using RentalManagement.MobileApi.Rag.Services;

namespace RentalManagement.MobileApi.Controllers;

/// <summary>
/// Endpoint thực nghiệm đánh giá chất lượng RAG (3 nhóm độ đo: Retrieval, Generation, Latency)
/// chạy có kiểm soát trên SQLite tạm — không ảnh hưởng dữ liệu thật.
/// </summary>
[ApiController]
[Authorize(Roles = UserRoles.Landlord)]
[Route("api/rag/evaluate")]
public class EvaluationController(RagEvaluationService evaluationService) : ControllerBase
{
    [HttpGet("dataset")]
    public ActionResult<ApiResponse<GoldenDatasetSummary>> GetDatasetSummary()
    {
        var summary = evaluationService.GetDatasetSummary();
        return Ok(ApiResponse<GoldenDatasetSummary>.Ok(summary));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<EvaluationSummaryResponse>>> RunBenchmark(
        [FromBody] EvaluationRequest? request,
        CancellationToken cancellationToken)
    {
        var report = await evaluationService.RunBenchmarkAsync(request, cancellationToken: cancellationToken);
        return Ok(ApiResponse<EvaluationSummaryResponse>.Ok(report, "Chạy thực nghiệm đánh giá RAG thành công."));
    }
}
