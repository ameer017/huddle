using API.Guests;
using API.RateLimiting;
using Application.Moderation.Command;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[Route("api/rooms/{publicId}/participants/{guestPublicId}")]
[EnableRateLimiting(ApiRateLimiting.RoomWritePolicy)]
public class ModerationController : BaseApiController
{
    private readonly BlockGuest _block;
    private readonly UnblockGuest _unblock;
    private readonly MuteGuest _mute;
    private readonly UnmuteGuest _unmute;

    public ModerationController(
        BlockGuest block,
        UnblockGuest unblock,
        MuteGuest mute,
        UnmuteGuest unmute
    )
    {
        _block = block;
        _unblock = unblock;
        _mute = mute;
        _unmute = unmute;
    }

    [HttpPost("block")]
    public async Task<IActionResult> Block(
        string publicId,
        string guestPublicId,
        CancellationToken cancellationToken
    )
    {
        await _block.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            guestPublicId,
            cancellationToken
        );
        return NoContent();
    }

    [HttpDelete("block")]
    public async Task<IActionResult> Unblock(
        string publicId,
        string guestPublicId,
        CancellationToken cancellationToken
    )
    {
        await _unblock.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            guestPublicId,
            cancellationToken
        );
        return NoContent();
    }

    [HttpPost("mute")]
    public async Task<IActionResult> Mute(
        string publicId,
        string guestPublicId,
        CancellationToken cancellationToken
    )
    {
        await _mute.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            guestPublicId,
            cancellationToken
        );
        return NoContent();
    }

    [HttpDelete("mute")]
    public async Task<IActionResult> Unmute(
        string publicId,
        string guestPublicId,
        CancellationToken cancellationToken
    )
    {
        await _unmute.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            guestPublicId,
            cancellationToken
        );
        return NoContent();
    }
}
