using Application.Activities.Core;
using Application.Guests.Core;
using Application.Moderation.Core;
using Application.Rooms.Core;
using Domain.Activities;
using Domain.Matchmaking;

namespace Application.Activities.Command;

public sealed class SubmitActivityAction
{
    private readonly IActivitySessionStore _sessions;
    private readonly IActivityStore _activities;
    private readonly GuestSessionLookup _guests;
    private readonly RoomAccess _access;
    private readonly ActivityPlayLoader _loader;
    private readonly ActivityViewFactory _views;
    private readonly AdvanceActivities _advance;
    private readonly IActivityNotifier _notifier;
    private readonly RoomSafety _safety;
    private readonly TimeProvider _clock;

    public SubmitActivityAction(
        IActivitySessionStore sessions,
        IActivityStore activities,
        GuestSessionLookup guests,
        RoomAccess access,
        ActivityPlayLoader loader,
        ActivityViewFactory views,
        AdvanceActivities advance,
        IActivityNotifier notifier,
        RoomSafety safety,
        TimeProvider clock
    )
    {
        _sessions = sessions;
        _activities = activities;
        _guests = guests;
        _access = access;
        _loader = loader;
        _views = views;
        _advance = advance;
        _notifier = notifier;
        _safety = safety;
        _clock = clock;
    }

    public async Task<ActivitySnapshot> ExecuteAsync(
        string? rawToken,
        string publicId,
        SubmitActivityRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (
            !string.IsNullOrWhiteSpace(request.GuestPublicId)
            || request.Score is not null
            || !string.IsNullOrWhiteSpace(request.Role)
        )
        {
            throw new ArgumentException("Activity actions cannot set player identity, score, or role.");
        }

        var guest = await _guests.RequireOnboardedAsync(rawToken, cancellationToken);
        var (preview, _) = await _access.RequireMembershipAsync(publicId, guest, cancellationToken);
        ActivitySnapshot? snapshot = null;
        await using (await ActivityRoomGate.AcquireAsync(preview.Id, cancellationToken))
        {
            await _sessions.ExecuteInTransactionAsync(
                async ct =>
                {
                    var (room, _) = await _access.RequireMembershipAsync(publicId, guest, ct);
                    var session = await _sessions.GetOpenByRoomIdAsync(room.Id, ct)
                        ?? throw new ActivityNotFoundException();
                    await _advance.AdvanceDueInPlaceAsync(session, ct);
                    session = await _sessions.GetOpenByRoomIdAsync(room.Id, ct)
                        ?? throw new ActivityNotFoundException();
                    if (!session.IsLive)
                    {
                        throw new ActivityConflictException("Activity is not accepting actions.");
                    }

                    var play = await _loader.LoadAsync(session, ct);
                    var player = play.Participants.FirstOrDefault(item =>
                        item.GuestSessionId == guest.Id && item.IsActive
                    );
                    if (player is null)
                    {
                        throw new RoomAccessDeniedException();
                    }

                    var activity = await _activities.GetByIdAsync(session.ActivityId, ct)
                        ?? throw new ActivityNotFoundException();
                    var module = ActivityModuleCatalog.Require(activity.Slug);
                    var publicIds = await _views.ReverseIdsAsync(play, ct);
                    if (
                        !string.IsNullOrWhiteSpace(request.TargetPublicId)
                        && publicIds.TryGetValue(request.TargetPublicId.Trim(), out var targetId)
                    )
                    {
                        var hidden = await _safety.HiddenGuestIdsAsync(guest.Id, room.Id, ct);
                        if (hidden.Contains(targetId))
                        {
                            throw new ArgumentException(
                                "Vote target is not in this activity.",
                                nameof(request)
                            );
                        }
                    }

                    var response = module.Accept(
                        play,
                        player,
                        new ActivityAction(
                            request.Vote,
                            request.OptionIndex,
                            request.Clue,
                            request.TargetPublicId
                        ),
                        _clock.GetUtcNow(),
                        publicIds
                    );
                    play.Responses.Add(response);
                    await _sessions.AddResponseAsync(response, ct);
                    await _sessions.SaveChangesAsync(ct);
                    await _advance.AdvanceDueInPlaceAsync(session, ct);
                    play = await _loader.LoadAsync(session, ct);
                    snapshot = await _views.CreateAsync(room.PublicId, play, guest.Id, ct);
                },
                cancellationToken
            );
        }

        var latest = snapshot ?? throw new ActivityNotFoundException();
        await _notifier.NotifyRoomAsync(publicId, cancellationToken);
        return latest;
    }
}
