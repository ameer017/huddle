using API.Guests;
using API.RateLimiting;
using Application.Presence.Command;
using Application.Presence.Queries;
using Domain.Presence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[Route("api/presence")]
public class PresenceController : BaseApiController
{
    private readonly HeartbeatLobbyPresence _heartbeat;
    private readonly ListLobbyPresence _list;

    public PresenceController(HeartbeatLobbyPresence heartbeat, ListLobbyPresence list)
    {
        _heartbeat = heartbeat;
        _list = list;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LobbyPresenceGuest>>> List(
        CancellationToken cancellationToken
    )
    {
        var guests = await _list.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            cancellationToken
        );
        return Ok(guests);
    }

    [HttpPost("heartbeat")]
    [EnableRateLimiting(ApiRateLimiting.GuestWritePolicy)]
    public async Task<IActionResult> Heartbeat(CancellationToken cancellationToken)
    {
        await _heartbeat.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            cancellationToken
        );
        return NoContent();
    }
}
