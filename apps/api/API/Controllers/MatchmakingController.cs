using API.Guests;
using API.RateLimiting;
using Application.Matchmaking.Command;
using Application.Matchmaking.Core;
using Application.Matchmaking.Queries;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[Route("api/matchmaking")]
public class MatchmakingController : BaseApiController
{
    private readonly EnqueueMatch _enqueue;
    private readonly GetCurrentTicket _current;
    private readonly LeaveQueue _leave;
    private readonly DeclineMatch _decline;

    public MatchmakingController(
        EnqueueMatch enqueue,
        GetCurrentTicket current,
        LeaveQueue leave,
        DeclineMatch decline
    )
    {
        _enqueue = enqueue;
        _current = current;
        _leave = leave;
        _decline = decline;
    }

    [HttpPost("quick")]
    [EnableRateLimiting(ApiRateLimiting.MatchmakingPolicy)]
    public async Task<ActionResult<MatchTicketView>> Quick(
        [FromBody] QuickMatchRequest request,
        CancellationToken cancellationToken
    )
    {
        var ticket = await _enqueue.QuickAsync(
            GuestSessionContext.GetToken(HttpContext),
            request,
            cancellationToken
        );
        return Ok(ticket);
    }

    [HttpPost("custom")]
    [EnableRateLimiting(ApiRateLimiting.MatchmakingPolicy)]
    public async Task<ActionResult<MatchTicketView>> Custom(
        [FromBody] CustomMatchRequest request,
        CancellationToken cancellationToken
    )
    {
        var ticket = await _enqueue.CustomAsync(
            GuestSessionContext.GetToken(HttpContext),
            request,
            cancellationToken
        );
        return Ok(ticket);
    }

    [HttpGet("tickets/current")]
    public async Task<ActionResult<MatchTicketView>> Current(CancellationToken cancellationToken)
    {
        var ticket = await _current.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            cancellationToken
        );
        return Ok(ticket);
    }

    [HttpDelete("tickets/current")]
    [EnableRateLimiting(ApiRateLimiting.MatchmakingPolicy)]
    public async Task<IActionResult> Leave(CancellationToken cancellationToken)
    {
        await _leave.ExecuteAsync(GuestSessionContext.GetToken(HttpContext), cancellationToken);
        return NoContent();
    }

    [HttpPost("tickets/current/decline")]
    [EnableRateLimiting(ApiRateLimiting.MatchmakingPolicy)]
    public async Task<IActionResult> Decline(CancellationToken cancellationToken)
    {
        await _decline.ExecuteAsync(GuestSessionContext.GetToken(HttpContext), cancellationToken);
        return NoContent();
    }
}
