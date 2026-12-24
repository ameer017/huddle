using API.Guests;
using API.RateLimiting;
using Application.Rooms.Command;
using Application.Rooms.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[Route("api/invitations")]
public class InvitationsController : BaseApiController
{
    private readonly JoinInvitation _joinInvitation;

    public InvitationsController(JoinInvitation joinInvitation)
    {
        _joinInvitation = joinInvitation;
    }

    [HttpPost("join")]
    [EnableRateLimiting(ApiRateLimiting.RoomJoinPolicy)]
    public async Task<ActionResult<RoomSummary>> Join(
        [FromBody] JoinInvitationRequest request,
        CancellationToken cancellationToken
    )
    {
        var room = await _joinInvitation.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            request?.Token,
            cancellationToken
        );
        return Ok(room);
    }
}
