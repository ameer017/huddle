using API.Guests;
using Application.Activities.Command;
using Application.Activities.Core;
using Application.Activities.Queries;
using Application.Guests.Core;
using Application.Rooms.Core;
using Microsoft.AspNetCore.SignalR;

namespace API.Activities;

public class ActivityHub : Hub
{
    private readonly GetActivitySnapshot _snapshot;
    private readonly StartActivity _start;
    private readonly SubmitActivityAction _submit;
    private readonly GuestSessionLookup _sessions;

    public ActivityHub(
        GetActivitySnapshot snapshot,
        StartActivity start,
        SubmitActivityAction submit,
        GuestSessionLookup sessions
    )
    {
        _snapshot = snapshot;
        _start = start;
        _submit = submit;
        _sessions = sessions;
    }

    public override async Task OnConnectedAsync()
    {
        try
        {
            await RequireGuestAsync();
        }
        catch (Exception)
        {
            Context.Abort();
            return;
        }

        await base.OnConnectedAsync();
    }

    public async Task<ActivitySnapshot> JoinActivity(string publicId)
    {
        var guest = await RequireGuestAsync();
        var snapshot = await ReadSnapshotAsync(publicId);
        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            GuestGroup(snapshot.RoomPublicId, guest.PublicId)
        );
        return snapshot;
    }

    public Task<ActivitySnapshot> GetSnapshot(string publicId) => JoinActivity(publicId);

    public async Task<ActivitySnapshot> Start(string publicId, string? activity, int? category = null)
    {
        await RequireGuestAsync();
        try
        {
            var snapshot = await _start.ExecuteAsync(
                Token,
                publicId,
                new StartActivityRequest(activity, category)
            );
            await JoinActivity(publicId);
            return snapshot;
        }
        catch (Exception exception)
        {
            throw ToHubException(exception);
        }
    }

    public async Task<ActivitySnapshot> Submit(string publicId, SubmitActivityRequest request)
    {
        await RequireGuestAsync();
        try
        {
            var snapshot = await _submit.ExecuteAsync(Token, publicId, request);
            await JoinActivity(publicId);
            return snapshot;
        }
        catch (Exception exception)
        {
            throw ToHubException(exception);
        }
    }

    public static string GuestGroup(string publicId, string guestPublicId) =>
        $"activity:{publicId}:{guestPublicId}";

    private async Task<ActivitySnapshot> ReadSnapshotAsync(string publicId)
    {
        try
        {
            return await _snapshot.ExecuteAsync(Token, publicId);
        }
        catch (Exception exception)
        {
            throw ToHubException(exception);
        }
    }

    private async Task<Domain.Guests.GuestSession> RequireGuestAsync()
    {
        try
        {
            return await _sessions.RequireOnboardedAsync(Token);
        }
        catch (Exception exception)
        {
            throw ToHubException(exception);
        }
    }

    private string? Token =>
        Context.GetHttpContext() is { } httpContext
            ? GuestSessionCookie.Read(httpContext.Request)
            : null;

    private static HubException ToHubException(Exception exception) =>
        exception switch
        {
            HubException hubException => hubException,
            GuestSessionInactiveException => new HubException("Guest session is not active."),
            GuestAgeNotAttestedException => new HubException("Age attestation is required."),
            GuestOnboardingRequiredException => new HubException("Onboarding is required."),
            RoomNotFoundException => new HubException("Room was not found."),
            RoomAccessDeniedException => new HubException("Room access is denied."),
            RoomNotJoinableException => new HubException("Room is not available."),
            ActivityNotFoundException => new HubException("Activity was not found."),
            ActivityConflictException conflict => new HubException(conflict.Message),
            InvalidOperationException invalid => new HubException(invalid.Message),
            ArgumentException argumentException => new HubException(
                PublicValidationTitle(argumentException)
            ),
            _ => new HubException("The activity request failed."),
        };

    private static string PublicValidationTitle(ArgumentException exception)
    {
        var message = exception.Message;
        if (string.IsNullOrEmpty(exception.ParamName))
        {
            return message;
        }

        var suffix = $" (Parameter '{exception.ParamName}')";
        return message.EndsWith(suffix, StringComparison.Ordinal)
            ? message[..^suffix.Length]
            : message;
    }
}
