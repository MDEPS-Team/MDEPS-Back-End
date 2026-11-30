using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using vantagePMO_platform.Iam.Infrastructure.Pipeline.Middleware.Attributes;
using vantagePMO_platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;

namespace vantagePMO_platform.Shared.Interfaces.Rest;

[AllowAnonymous]
[ApiController]
[Route("api/v1/health")]
[Produces(MediaTypeNames.Application.Json)]
public class HealthController(AppDbContext dbContext) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetHealth()
    {
        try
        {
            if (await dbContext.Database.CanConnectAsync())
            {
                return Ok(new
                {
                    status = "healthy",
                    database = "connected",
                    timestamp = DateTimeOffset.UtcNow.ToString("O")
                });
            }
        }
        catch
        {
            // The health response intentionally hides database connection details.
        }

        return StatusCode(StatusCodes.Status503ServiceUnavailable, new
        {
            status = "unhealthy",
            database = "disconnected",
            timestamp = DateTimeOffset.UtcNow.ToString("O")
        });
    }
}
