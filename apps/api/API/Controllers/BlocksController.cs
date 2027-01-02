using API.Guests;
using API.RateLimiting;
using Application.Moderation.Command;
using Application.Moderation.Core;
using Application.Moderation.Queries;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[Route("api/blocks")]
public class BlocksController : BaseApiController
{
    private readonly BlockParticipant _block;
    private readonly UnblockParticipant _unblock;
    private readonly ListBlockedGuests _list;

    public BlocksController(
        BlockParticipant block,
        UnblockParticipant unblock,
        ListBlockedGuests list
    )
    {
        _block = block;
        _unblock = unblock;
        _list = list;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<HiddenGuestView>>> List(
        CancellationToken cancellationToken
    )
    {
        var blocked = await _list.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            cancellationToken
        );
        return Ok(blocked);
    }

    [HttpPost]
    [EnableRateLimiting(ApiRateLimiting.ModerationPolicy)]
    public async Task<IActionResult> Create(
        [FromBody] ModerationTargetRequest request,
        CancellationToken cancellationToken
    )
    {
        await _block.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            request,
            cancellationToken
        );
        return NoContent();
    }

    [HttpDelete("{guestPublicId}")]
    [EnableRateLimiting(ApiRateLimiting.ModerationPolicy)]
    public async Task<IActionResult> Remove(
        string guestPublicId,
        CancellationToken cancellationToken
    )
    {
        await _unblock.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            guestPublicId,
            cancellationToken
        );
        return NoContent();
    }
}
