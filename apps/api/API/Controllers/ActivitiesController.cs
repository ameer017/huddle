using API.Guests;
using API.RateLimiting;
using Application.Activities.Command;
using Application.Activities.Core;
using Application.Activities.Queries;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[Route("api/rooms/{publicId}/activity")]
public class ActivitiesController : BaseApiController
{
    private readonly GetActivitySnapshot _snapshot;
    private readonly StartActivity _start;
    private readonly SubmitActivityAction _submit;

    public ActivitiesController(
        GetActivitySnapshot snapshot,
        StartActivity start,
        SubmitActivityAction submit
    )
    {
        _snapshot = snapshot;
        _start = start;
        _submit = submit;
    }

    [HttpGet]
    public async Task<ActionResult<ActivitySnapshot>> Get(
        string publicId,
        CancellationToken cancellationToken
    )
    {
        var snapshot = await _snapshot.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            cancellationToken
        );
        return Ok(snapshot);
    }

    [HttpPost("start")]
    [EnableRateLimiting(ApiRateLimiting.ActivityPolicy)]
    public async Task<ActionResult<ActivitySnapshot>> Start(
        string publicId,
        [FromBody] StartActivityRequest? request,
        CancellationToken cancellationToken
    )
    {
        var snapshot = await _start.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            request ?? new StartActivityRequest(null),
            cancellationToken
        );
        return Ok(snapshot);
    }

    [HttpPost("actions")]
    [EnableRateLimiting(ApiRateLimiting.ActivityPolicy)]
    public async Task<ActionResult<ActivitySnapshot>> Submit(
        string publicId,
        [FromBody] SubmitActivityRequest request,
        CancellationToken cancellationToken
    )
    {
        var snapshot = await _submit.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            request,
            cancellationToken
        );
        return Ok(snapshot);
    }
}
