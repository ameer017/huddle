using Application.Activities.Core;
using Application.Guests.Core;
using Application.Rooms.Core;
using Domain.Activities;
using Domain.Matchmaking;
using Domain.Rooms;

namespace Application.Activities.Command;

public sealed class StartActivity
{
    private readonly IActivitySessionStore _sessions;
    private readonly IActivityStore _activities;
    private readonly IRoomStore _rooms;
    private readonly GuestSessionLookup _guests;
    private readonly RoomAccess _access;
    private readonly EnsurePendingActivity _pending;
    private readonly ActivityPlayLoader _loader;
    private readonly ActivityViewFactory _views;
    private readonly IActivityNotifier _notifier;
    private readonly IWouldYouRatherSource _prompts;
    private readonly ITriviaSource _trivia;
    private readonly ActivitySettings _settings;
    private readonly TimeProvider _clock;

    public StartActivity(
        IActivitySessionStore sessions,
        IActivityStore activities,
        IRoomStore rooms,
        GuestSessionLookup guests,
        RoomAccess access,
        EnsurePendingActivity pending,
        ActivityPlayLoader loader,
        ActivityViewFactory views,
        IActivityNotifier notifier,
        IWouldYouRatherSource prompts,
        ITriviaSource trivia,
        ActivitySettings settings,
        TimeProvider clock
    )
    {
        _sessions = sessions;
        _activities = activities;
        _rooms = rooms;
        _guests = guests;
        _access = access;
        _pending = pending;
        _loader = loader;
        _views = views;
        _notifier = notifier;
        _prompts = prompts;
        _trivia = trivia;
        _settings = settings;
        _clock = clock;
    }

    public async Task<ActivitySnapshot> ExecuteAsync(
        string? rawToken,
        string publicId,
        StartActivityRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _guests.RequireOnboardedAsync(rawToken, cancellationToken);
        var (preview, membership) = await _access.RequireMembershipAsync(
            publicId,
            guest,
            cancellationToken
        );
        var activity = await ResolveActivityAsync(preview, membership, request, cancellationToken);
        IReadOnlyList<WouldYouRatherPrompt>? prompts = null;
        IReadOnlyList<TriviaQuestion>? questions = null;
        if (
            activity.Slug == ActivityCatalog.WouldYouRather.Slug
            || activity.Slug == ActivityCatalog.Trivia.Slug
        )
        {
            var open = await _sessions.GetOpenByRoomIdAsync(preview.Id, cancellationToken);
            if (open is null || open.Status == ActivitySessionStatus.Pending)
            {
                var members = await _rooms.ListActiveParticipantsAsync(preview.Id, cancellationToken);
                if (members.Count < activity.MinPlayers)
                {
                    throw new ActivityConflictException("Not enough players to start.");
                }

                if (activity.Slug == ActivityCatalog.WouldYouRather.Slug)
                {
                    prompts = await _prompts.DealAsync(_settings.Timing.RoundCount, cancellationToken);
                }
                else
                {
                    questions = await _trivia.DealAsync(
                        _settings.Timing.RoundCount,
                        request.Category,
                        cancellationToken
                    );
                }
            }
        }

        ActivitySnapshot? snapshot = null;
        await using (await ActivityRoomGate.AcquireAsync(preview.Id, cancellationToken))
        {
            await _sessions.ExecuteInTransactionAsync(
                async ct =>
                {
                    var (room, membership) = await _access.RequireMembershipAsync(publicId, guest, ct);
                    var now = _clock.GetUtcNow();
                    if (!room.IsActive(now))
                    {
                        throw new RoomNotJoinableException();
                    }

                    var activity = await ResolveActivityAsync(room, membership, request, ct);
                    if (room.ActivityId is null)
                    {
                        room.AssignActivity(activity.Id);
                        await _rooms.SaveChangesAsync(ct);
                    }

                    await _pending.ExecuteAsync(room, activity.Id, ct);
                    await _sessions.SaveChangesAsync(ct);

                    var session = await _sessions.GetOpenByRoomIdAsync(room.Id, ct)
                        ?? throw new ActivityNotFoundException();
                    if (session.Status != ActivitySessionStatus.Pending)
                    {
                        throw new ActivityConflictException("Activity has already started.");
                    }

                    var play = await _loader.LoadAsync(session, ct);
                    await SyncParticipantsAsync(play, room, now, ct);
                    if (play.ActivePlayers.Count < activity.MinPlayers)
                    {
                        throw new ActivityConflictException("Not enough players to start.");
                    }

                    var module = ActivityModuleCatalog.Require(activity.Slug);
                    StartModule(module, play, now, prompts, questions);
                    foreach (var round in play.Rounds)
                    {
                        await _sessions.AddRoundAsync(round, ct);
                    }

                    await _sessions.SaveChangesAsync(ct);
                    snapshot = await _views.CreateAsync(room.PublicId, play, guest.Id, ct);
                },
                cancellationToken
            );
        }

        await _notifier.NotifyRoomAsync(publicId, cancellationToken);
        return snapshot ?? throw new ActivityNotFoundException();
    }

    private void StartModule(
        IActivityModule module,
        ActivityPlay play,
        DateTimeOffset now,
        IReadOnlyList<WouldYouRatherPrompt>? prompts,
        IReadOnlyList<TriviaQuestion>? questions
    )
    {
        if (module is WouldYouRatherModule wouldYouRather)
        {
            if (prompts is not null)
            {
                wouldYouRather.Start(play, now, _settings.Timing, prompts);
                return;
            }

            wouldYouRather.Start(play, now, _settings.Timing, Random.Shared);
            return;
        }

        if (module is TriviaModule trivia)
        {
            if (questions is not null)
            {
                trivia.Start(play, now, _settings.Timing, questions);
                return;
            }

            trivia.Start(play, now, _settings.Timing, Random.Shared);
            return;
        }

        module.Start(play, now, _settings.Timing, Random.Shared);
    }

    private async Task SyncParticipantsAsync(
        ActivityPlay play,
        Room room,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var members = await _rooms.ListActiveParticipantsAsync(room.Id, cancellationToken);
        var existing = play.Participants.Select(player => player.GuestSessionId).ToHashSet();
        foreach (var member in members)
        {
            if (!existing.Add(member.GuestSessionId))
            {
                continue;
            }

            var participant = new ActivityParticipant(
                now,
                Guid.NewGuid(),
                play.Session.Id,
                member.GuestSessionId
            );
            play.Participants.Add(participant);
            await _sessions.AddParticipantAsync(participant, cancellationToken);
        }
    }

    private async Task<Activity> ResolveActivityAsync(
        Room room,
        RoomParticipant membership,
        StartActivityRequest request,
        CancellationToken cancellationToken
    )
    {
        if (room.IsMatched)
        {
            if (room.ActivityId is not Guid matchedActivityId)
            {
                throw new ActivityNotFoundException();
            }

            return await _activities.GetByIdAsync(matchedActivityId, cancellationToken)
                ?? throw new ActivityNotFoundException();
        }

        if (membership.Role != RoomRole.Host || room.HostGuestSessionId != membership.GuestSessionId)
        {
            throw new RoomAccessDeniedException();
        }

        if (string.IsNullOrWhiteSpace(request.Activity) && room.ActivityId is null)
        {
            throw new ArgumentException("Activity is required.", nameof(request));
        }

        if (room.ActivityId is Guid existingId)
        {
            return await _activities.GetByIdAsync(existingId, cancellationToken)
                ?? throw new ActivityNotFoundException();
        }

        var activity = await _activities.GetBySlugAsync(request.Activity!, cancellationToken);
        return activity ?? throw new ArgumentException("Activity is not available.", nameof(request));
    }
}
