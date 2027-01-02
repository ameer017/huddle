using API.Guests;
using API.RateLimiting;
using Application.Moderation.Command;
using Application.Moderation.Core;
using Application.Moderation.Queries;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[Route("api/mutes")]
public class MutesController : BaseApiController
{
    private readonly MuteParticipant _mute;
    private readonly UnmuteParticipant _unmute;
    private readonly ListMutedGuests _list;

    public MutesController(MuteParticipant mute, UnmuteParticipant unmute, ListMutedGuests list)
    {
        _mute = mute;
        _unmute = unmute;
        _list = list;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<HiddenGuestView>>> List(
        [FromQuery] string? roomPublicId,
        CancellationToken cancellationToken
    )
    {
        var muted = await _list.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            roomPublicId,
            cancellationToken
        );
        return Ok(muted);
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

    [HttpDelete("{roomPublicId}/{guestPublicId}")]
    [EnableRateLimiting(ApiRateLimiting.ModerationPolicy)]
    public async Task<IActionResult> Remove(
        string roomPublicId,
        string guestPublicId,
        CancellationToken cancellationToken
    )
    {
        await _unmute.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            roomPublicId,
            guestPublicId,
            cancellationToken
        );
        return NoContent();
    }
}
