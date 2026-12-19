using Microsoft.AspNetCore.Mvc;
using RentalManagement.MobileApi.Common;

namespace RentalManagement.MobileApi.Controllers;

[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(ApiResponse<object>.Ok(new
    {
        service = "RentalManagement.MobileApi",
        status = "Healthy",
        timestamp = DateTime.UtcNow
    }));
}
