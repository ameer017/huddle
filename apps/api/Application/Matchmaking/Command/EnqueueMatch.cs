using Application.Guests.Core;
using Application.Matchmaking.Core;
using Domain.Matchmaking;
using Microsoft.EntityFrameworkCore;

namespace Application.Matchmaking.Command;

public sealed class EnqueueMatch
{
    private readonly IMatchmakingStore _tickets;
    private readonly IActivityStore _activities;
    private readonly IMatchQueue _queue;
    private readonly IMatchLobbyPresence _lobby;
    private readonly GuestSessionLookup _sessions;
    private readonly MatchTicketReader _reader;
    private readonly MatchmakingSettings _settings;
    private readonly TimeProvider _clock;

    public EnqueueMatch(
        IMatchmakingStore tickets,
        IActivityStore activities,
        IMatchQueue queue,
        IMatchLobbyPresence lobby,
        GuestSessionLookup sessions,
        MatchTicketReader reader,
        MatchmakingSettings settings,
        TimeProvider clock
    )
    {
        _tickets = tickets;
        _activities = activities;
        _queue = queue;
        _lobby = lobby;
        _sessions = sessions;
        _reader = reader;
        _settings = settings;
        _clock = clock;
    }

    public Task<MatchTicketView> QuickAsync(
        string? rawToken,
        QuickMatchRequest request,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(
            rawToken,
            request.Activity,
            MatchmakingMode.Quick,
            null,
            null,
            request.Interests,
            cancellationToken
        );

    public Task<MatchTicketView> CustomAsync(
        string? rawToken,
        CustomMatchRequest request,
        CancellationToken cancellationToken = default
    ) =>
        ExecuteAsync(
            rawToken,
            request.Activity,
            MatchmakingMode.Custom,
            request.GroupSize,
            request.Language,
            request.Interests,
            cancellationToken
        );

    private async Task<MatchTicketView> ExecuteAsync(
        string? rawToken,
        string? activitySlug,
        MatchmakingMode mode,
        int? groupSize,
        string? language,
        IReadOnlyList<string>? interests,
        CancellationToken cancellationToken
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var existing = await _tickets.GetOpenByGuestAsync(guest.Id, cancellationToken);
        if (existing is not null)
        {
            await TouchRestIfQueuedAsync(guest.Id, cancellationToken);
            return await _reader.ToViewAsync(existing, cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(activitySlug))
        {
            throw new ArgumentException("Activity is required.", nameof(activitySlug));
        }

        var activity = await _activities.GetBySlugAsync(activitySlug, cancellationToken);
        if (activity is null)
        {
            throw new ArgumentException("Activity is not available.", nameof(activitySlug));
        }

        await TouchRestIfQueuedAsync(guest.Id, cancellationToken);

        var now = _clock.GetUtcNow();
        var ticket = new MatchmakingTicket(
            now,
            Guid.NewGuid(),
            guest.Id,
            mode,
            activity,
            groupSize,
            language,
            _settings.QueueTtl
        );
        var preferenceKeys = NormalizeInterests(interests);

        try
        {
            await _tickets.ExecuteInTransactionAsync(
                async ct =>
                {
                    var raced = await _tickets.GetOpenByGuestAsync(guest.Id, ct);
                    if (raced is not null)
                    {
                        ticket = raced;
                        return;
                    }

                    await _tickets.AddTicketAsync(ticket, ct);
                    foreach (var interest in preferenceKeys)
                    {
                        await _tickets.AddPreferenceAsync(
                            new MatchmakingPreference(ticket.Id, interest),
                            ct
                        );
                    }

                    await _tickets.SaveChangesAsync(ct);
                },
                cancellationToken
            );
        }
        catch (DbUpdateException)
        {
            var raced = await _tickets.GetOpenByGuestAsync(guest.Id, cancellationToken);
            if (raced is null)
            {
                throw;
            }

            await TouchRestIfQueuedAsync(guest.Id, cancellationToken);
            return await _reader.ToViewAsync(raced, cancellationToken);
        }

        if (ticket.IsQueued)
        {
            await EnqueueRedisAsync(ticket, activity.Slug, cancellationToken);
        }

        return await _reader.ToViewAsync(ticket, cancellationToken);
    }

    private async Task TouchRestIfQueuedAsync(Guid guestSessionId, CancellationToken cancellationToken)
    {
        if (
            await _lobby.HasConnectionAsync(guestSessionId, cancellationToken)
            || await _lobby.HasUsedLobbyAsync(guestSessionId, cancellationToken)
        )
        {
            return;
        }

        await _lobby.TouchRestAsync(guestSessionId, _settings.DisconnectGrace, cancellationToken);
    }

    private async Task EnqueueRedisAsync(
        MatchmakingTicket ticket,
        string activitySlug,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var entry = new MatchQueueEntry(
                ticket.Id,
                ticket.GuestSessionId,
                MatchQueueKey.For(ticket, activitySlug),
                ticket.CreatedAt,
                ticket.ExpiresAt
            );
            var queuedId = await _queue.EnqueueAsync(entry, cancellationToken);
            if (queuedId != ticket.Id)
            {
                var current = await _tickets.GetByIdAsync(queuedId, cancellationToken);
                if (current is not null && current.IsOpen)
                {
                    ticket.Cancel();
                    await _tickets.SaveChangesAsync(cancellationToken);
                }
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ticket.Cancel();
            await _tickets.SaveChangesAsync(cancellationToken);
            throw new MatchmakingUnavailableException();
        }
    }

    private static IReadOnlyList<string> NormalizeInterests(IReadOnlyList<string>? interests)
    {
        if (interests is null || interests.Count == 0)
        {
            return [];
        }

        var keys = interests
            .Select(MatchmakingPreference.NormalizeInterestKey)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (keys.Count > MatchmakingLimits.MaxInterestCount)
        {
            throw new ArgumentException("Too many interests.", nameof(interests));
        }

        return keys;
    }
}
