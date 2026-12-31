using Application.Activities.Core;
using Application.Guests.Core;
using Application.Matchmaking.Core;
using Application.Moderation.Core;
using Application.Rooms.Core;
using Microsoft.AspNetCore.Diagnostics;

namespace API.Guests;

public sealed class GuestSessionExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        if (exception is GuestSessionInactiveException)
        {
            await WriteProblemAsync(
                httpContext,
                "Guest session is not active.",
                StatusCodes.Status401Unauthorized
            );
            return true;
        }

        if (exception is GuestAgeNotAttestedException)
        {
            await WriteProblemAsync(
                httpContext,
                "Age attestation is required.",
                StatusCodes.Status403Forbidden
            );
            return true;
        }

        if (exception is GuestOnboardingRequiredException)
        {
            await WriteProblemAsync(
                httpContext,
                "Onboarding is required.",
                StatusCodes.Status403Forbidden
            );
            return true;
        }

        if (exception is RoomNotFoundException)
        {
            await WriteProblemAsync(
                httpContext,
                "Room was not found.",
                StatusCodes.Status404NotFound
            );
            return true;
        }

        if (exception is RoomAccessDeniedException)
        {
            await WriteProblemAsync(
                httpContext,
                "Room access is denied.",
                StatusCodes.Status403Forbidden
            );
            return true;
        }

        if (exception is RoomFullException)
        {
            await WriteProblemAsync(httpContext, "Room is full.", StatusCodes.Status409Conflict);
            return true;
        }

        if (exception is RoomNotJoinableException)
        {
            await WriteProblemAsync(
                httpContext,
                "Room is not available.",
                StatusCodes.Status409Conflict
            );
            return true;
        }

        if (exception is ModerationTargetNotFoundException)
        {
            await WriteProblemAsync(
                httpContext,
                "Participant was not found.",
                StatusCodes.Status404NotFound
            );
            return true;
        }

        if (exception is RoomMutedException)
        {
            await WriteProblemAsync(
                httpContext,
                "You are muted in this room.",
                StatusCodes.Status403Forbidden
            );
            return true;
        }

        if (exception is RoomBannedException)
        {
            await WriteProblemAsync(
                httpContext,
                "You cannot join this room.",
                StatusCodes.Status403Forbidden
            );
            return true;
        }

        if (exception is MatchTicketNotFoundException)
        {
            await WriteProblemAsync(
                httpContext,
                "No active matchmaking ticket.",
                StatusCodes.Status404NotFound
            );
            return true;
        }

        if (exception is MatchTicketConflictException conflict)
        {
            await WriteProblemAsync(httpContext, conflict.Message, StatusCodes.Status409Conflict);
            return true;
        }

        if (exception is MatchmakingUnavailableException)
        {
            await WriteProblemAsync(
                httpContext,
                "Matchmaking is unavailable.",
                StatusCodes.Status503ServiceUnavailable
            );
            return true;
        }

        if (exception is ActivityNotFoundException)
        {
            await WriteProblemAsync(
                httpContext,
                "Activity was not found.",
                StatusCodes.Status404NotFound
            );
            return true;
        }

        if (exception is ActivityConflictException conflictActivity)
        {
            await WriteProblemAsync(
                httpContext,
                conflictActivity.Message,
                StatusCodes.Status409Conflict
            );
            return true;
        }

        if (exception is InvalidOperationException invalidOperation)
        {
            await WriteProblemAsync(
                httpContext,
                invalidOperation.Message,
                StatusCodes.Status409Conflict
            );
            return true;
        }

        if (exception is ArgumentException argumentException)
        {
            await WriteProblemAsync(
                httpContext,
                PublicValidationTitle(argumentException),
                StatusCodes.Status400BadRequest
            );
            return true;
        }

        return false;
    }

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

    private static Task WriteProblemAsync(HttpContext httpContext, string title, int statusCode) =>
        Results.Problem(title: title, statusCode: statusCode).ExecuteAsync(httpContext);
}
