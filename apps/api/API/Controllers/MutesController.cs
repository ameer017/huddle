using API.Guests;
using API.RateLimiting;
using Application.Moderation.Command;
using Application.Moderation.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[Route("api/mutes")]
public class MutesController : BaseApiController
{
    private readonly MuteParticipant _mute;

    public MutesController(MuteParticipant mute)
    {
        _mute = mute;
    }

    [HttpPost]
    [EnableRateLimiting(ApiRateLimiting.ModerationPolicy)]
    public async Task<IActionResult> Create(
        [FromBody] ModerationTargetRequest request,
        CancellationToken cancellationToken
    )
    {
        await _mute.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            request,
            cancellationToken
        );
        return NoContent();
    }
}
