using Microsoft.AspNetCore.Mvc;
using TripMateAI.Application.Common;

namespace TripMateAI.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    /// <summary>Liveness probe.</summary>
    [HttpGet]
    public ActionResult<ApiResponse<object>> Get() =>
        Ok(ApiResponse<object>.Ok(new { status = "healthy", utc = DateTime.UtcNow }));
}
