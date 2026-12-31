using API.Guests;
using API.RateLimiting;
using Application.Moderation.Command;
using Application.Moderation.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[Route("api/reports")]
public class ReportsController : BaseApiController
{
    private readonly ReportParticipant _report;

    public ReportsController(ReportParticipant report)
    {
        _report = report;
    }

    [HttpPost]
    [EnableRateLimiting(ApiRateLimiting.ReportPolicy)]
    public async Task<IActionResult> Create(
        [FromBody] ReportRequest request,
        CancellationToken cancellationToken
    )
    {
        var store = HttpContext.RequestServices.GetRequiredService<ApiRateLimitStore>();
        if (await store.IsFloodedAsync(HttpContext, cancellationToken))
        {
            return new ObjectResult(new { title = "Too many requests.", status = 429 })
            {
                StatusCode = StatusCodes.Status429TooManyRequests,
                ContentTypes = { "application/problem+json" },
            };
        }

        await _report.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            request,
            cancellationToken
        );
        return NoContent();
    }
}
