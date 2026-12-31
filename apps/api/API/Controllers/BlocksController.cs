using API.Guests;
using API.RateLimiting;
using Application.Moderation.Command;
using Application.Moderation.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[Route("api/blocks")]
public class BlocksController : BaseApiController
{
    private readonly BlockParticipant _block;

    public BlocksController(BlockParticipant block)
    {
        _block = block;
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
}
