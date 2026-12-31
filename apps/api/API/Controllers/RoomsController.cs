using API.Chat;
using API.Guests;
using API.RateLimiting;
using Application.Moderation.Command;
using Application.Moderation.Core;
using Application.Rooms.Command;
using Application.Rooms.Core;
using Application.Rooms.Queries;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[Route("api/rooms")]
public class RoomsController : BaseApiController
{
    private readonly ListPublicRooms _listPublicRooms;
    private readonly ListMyRooms _listMyRooms;
    private readonly CreateRoom _createRoom;
    private readonly GetRoom _getRoom;
    private readonly ListParticipants _listParticipants;
    private readonly JoinPublicRoom _joinPublicRoom;
    private readonly LeaveRoom _leaveRoom;
    private readonly CloseRoom _closeRoom;
    private readonly ReissueInvitation _reissueInvitation;
    private readonly KickParticipant _kick;
    private readonly HostMuteParticipant _hostMute;
    private readonly RoomHubNotifier _realtime;
    private readonly ILogger<RoomsController> _logger;

    public RoomsController(
        ListPublicRooms listPublicRooms,
        ListMyRooms listMyRooms,
        CreateRoom createRoom,
        GetRoom getRoom,
        ListParticipants listParticipants,
        JoinPublicRoom joinPublicRoom,
        LeaveRoom leaveRoom,
        CloseRoom closeRoom,
        ReissueInvitation reissueInvitation,
        KickParticipant kick,
        HostMuteParticipant hostMute,
        RoomHubNotifier realtime,
        ILogger<RoomsController> logger
    )
    {
        _listPublicRooms = listPublicRooms;
        _listMyRooms = listMyRooms;
        _createRoom = createRoom;
        _getRoom = getRoom;
        _listParticipants = listParticipants;
        _joinPublicRoom = joinPublicRoom;
        _leaveRoom = leaveRoom;
        _closeRoom = closeRoom;
        _reissueInvitation = reissueInvitation;
        _kick = kick;
        _hostMute = hostMute;
        _realtime = realtime;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RoomSummary>>> List(
        CancellationToken cancellationToken
    )
    {
        var rooms = await _listPublicRooms.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            cancellationToken
        );
        return Ok(rooms);
    }

    [HttpGet("mine")]
    public async Task<ActionResult<IReadOnlyList<RoomSummary>>> Mine(
        CancellationToken cancellationToken
    )
    {
        var rooms = await _listMyRooms.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            cancellationToken
        );
        return Ok(rooms);
    }

    [HttpPost]
    [EnableRateLimiting(ApiRateLimiting.RoomWritePolicy)]
    public async Task<ActionResult<CreatedRoom>> Create(
        [FromBody] CreateRoomRequest request,
        CancellationToken cancellationToken
    )
    {
        var created = await _createRoom.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            request,
            cancellationToken
        );
        return Ok(created);
    }

    [HttpGet("{publicId}")]
    public async Task<ActionResult<RoomSummary>> Get(
        string publicId,
        CancellationToken cancellationToken
    )
    {
        var room = await _getRoom.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            cancellationToken
        );
        return Ok(room);
    }

    [HttpGet("{publicId}/participants")]
    public async Task<ActionResult<IReadOnlyList<RoomParticipantView>>> Participants(
        string publicId,
        CancellationToken cancellationToken
    )
    {
        var participants = await _listParticipants.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            cancellationToken
        );
        return Ok(participants);
    }

    [HttpPost("{publicId}/join")]
    [EnableRateLimiting(ApiRateLimiting.RoomJoinPolicy)]
    public async Task<ActionResult<RoomSummary>> Join(
        string publicId,
        CancellationToken cancellationToken
    )
    {
        var room = await _joinPublicRoom.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            cancellationToken
        );
        return Ok(room);
    }

    [HttpPost("{publicId}/leave")]
    [EnableRateLimiting(ApiRateLimiting.RoomWritePolicy)]
    public async Task<IActionResult> Leave(string publicId, CancellationToken cancellationToken)
    {
        await _leaveRoom.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            cancellationToken
        );
        var profile = GuestSessionContext.GetProfile(HttpContext);
        if (profile is not null)
        {
            await NotifyAsync(
                () => _realtime.NotifyLeftAsync(publicId, profile, cancellationToken),
                publicId
            );
        }

        return NoContent();
    }

    [HttpPost("{publicId}/close")]
    [EnableRateLimiting(ApiRateLimiting.RoomWritePolicy)]
    public async Task<IActionResult> Close(string publicId, CancellationToken cancellationToken)
    {
        await _closeRoom.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            cancellationToken
        );
        await NotifyAsync(() => _realtime.NotifyClosedAsync(publicId, cancellationToken), publicId);
        return NoContent();
    }

    [HttpPost("{publicId}/kick")]
    [EnableRateLimiting(ApiRateLimiting.ModerationPolicy)]
    public async Task<IActionResult> Kick(
        string publicId,
        [FromBody] ModerationTargetRequest request,
        CancellationToken cancellationToken
    )
    {
        var kicked = await _kick.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            request?.GuestPublicId,
            cancellationToken
        );
        // NotifyGuestAsync looks up connections in presence, so the kicked guest has to hear this before they are dropped.
        await NotifyAsync(
            () =>
                _realtime.NotifyGuestAsync(
                    publicId,
                    kicked.PublicId,
                    "ModerationNotice",
                    new ModerationNotice("kicked", publicId),
                    cancellationToken
                ),
            publicId
        );
        await _realtime.DropGuestAsync(publicId, kicked.PublicId, cancellationToken);
        await NotifyAsync(
            () => _realtime.NotifyLeftAsync(publicId, kicked, cancellationToken),
            publicId
        );

        return NoContent();
    }

    [HttpPost("{publicId}/mute")]
    [EnableRateLimiting(ApiRateLimiting.ModerationPolicy)]
    public async Task<IActionResult> HostMute(
        string publicId,
        [FromBody] ModerationTargetRequest request,
        CancellationToken cancellationToken
    )
    {
        await _hostMute.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            request?.GuestPublicId,
            cancellationToken
        );
        if (!string.IsNullOrWhiteSpace(request?.GuestPublicId))
        {
            await NotifyAsync(
                () =>
                    _realtime.NotifyGuestAsync(
                        publicId,
                        request.GuestPublicId.Trim(),
                        "ModerationNotice",
                        new ModerationNotice("muted", publicId),
                        cancellationToken
                    ),
                publicId
            );
        }

        return NoContent();
    }

    [HttpPost("{publicId}/invitations")]
    [EnableRateLimiting(ApiRateLimiting.RoomWritePolicy)]
    public async Task<ActionResult<CreatedRoom>> ReissueInvitation(
        string publicId,
        CancellationToken cancellationToken
    )
    {
        var created = await _reissueInvitation.ExecuteAsync(
            GuestSessionContext.GetToken(HttpContext),
            publicId,
            cancellationToken
        );
        return Ok(created);
    }

    private async Task NotifyAsync(Func<Task> notify, string publicId)
    {
        try
        {
            await notify();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Room {PublicId} was updated, but live clients were not fully notified.",
                publicId
            );
        }
    }
}
