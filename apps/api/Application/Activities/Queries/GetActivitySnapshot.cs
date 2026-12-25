using Application.Activities.Command;
using Application.Activities.Core;
using Application.Guests.Core;
using Application.Rooms.Core;
using Domain.Activities;
using Domain.Guests;
using Domain.Rooms;

namespace Application.Activities.Queries;

public sealed class GetActivitySnapshot
{
    private readonly IActivitySessionStore _sessions;
    private readonly IGuestSessionStore _guests;
    private readonly IRoomStore _rooms;
    private readonly GuestSessionLookup _lookup;
    private readonly RoomAccess _access;
    private readonly ActivityPlayLoader _loader;
    private readonly ActivityViewFactory _views;
    private readonly AdvanceActivities _advance;

    public GetActivitySnapshot(
        IActivitySessionStore sessions,
        IGuestSessionStore guests,
        IRoomStore rooms,
        GuestSessionLookup lookup,
        RoomAccess access,
        ActivityPlayLoader loader,
        ActivityViewFactory views,
        AdvanceActivities advance
    )
    {
        _sessions = sessions;
        _guests = guests;
        _rooms = rooms;
        _lookup = lookup;
        _access = access;
        _loader = loader;
        _views = views;
        _advance = advance;
    }

    public async Task<ActivitySnapshot> ExecuteAsync(
        string? rawToken,
        string publicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _lookup.RequireOnboardedAsync(rawToken, cancellationToken);
        return await ForGuestAsync(guest, publicId, cancellationToken);
    }

    public async Task<ActivitySnapshot> ForGuestAsync(
        GuestSession guest,
        string publicId,
        CancellationToken cancellationToken = default
    )
    {
        var (room, _) = await _access.RequireMembershipAsync(publicId, guest, cancellationToken);
        var session =
            await _sessions.GetOpenByRoomIdAsync(room.Id, cancellationToken)
            ?? await _sessions.GetByRoomIdAsync(room.Id, cancellationToken);
        if (session is null)
        {
            throw new ActivityNotFoundException();
        }

        if (session.IsLive)
        {
            await _advance.AdvanceIfDueAsync(session, cancellationToken);
        }

        session =
            await _sessions.GetByRoomIdAsync(room.Id, cancellationToken)
            ?? throw new ActivityNotFoundException();
        var play = await _loader.LoadAsync(session, cancellationToken);
        if (
            session.Status != ActivitySessionStatus.Pending
            && play.Participants.All(player => player.GuestSessionId != guest.Id || !player.IsActive)
        )
        {
            throw new ActivityNotFoundException();
        }

        return await _views.CreateAsync(room.PublicId, play, guest.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<(GuestSession Guest, ActivitySnapshot Snapshot)>> ForRoomAsync(
        string publicId,
        CancellationToken cancellationToken = default
    )
    {
        var room = await _rooms.GetByPublicIdAsync(publicId, cancellationToken);
        if (room is null)
        {
            return [];
        }

        var members = await _rooms.ListActiveParticipantsAsync(room.Id, cancellationToken);
        var views = new List<(GuestSession Guest, ActivitySnapshot Snapshot)>();
        foreach (var member in members)
        {
            var guest = await _guests.GetByIdAsync(member.GuestSessionId, cancellationToken);
            if (guest is null)
            {
                continue;
            }

            try
            {
                views.Add((guest, await ForGuestAsync(guest, publicId, cancellationToken)));
            }
            catch (Exception exception)
                when (exception
                    is ActivityNotFoundException
                        or RoomNotFoundException
                        or RoomAccessDeniedException
                )
            {
                // A member who left during fan-out should not block the rest of the room.
            }
        }

        return views;
    }
}
