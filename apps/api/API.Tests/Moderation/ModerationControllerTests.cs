using System.Net;
using API.Guests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Persistence;

namespace API.Tests.Moderation;

public class ModerationControllerTests : IClassFixture<ModerationApiFixture>
{
    private readonly ModerationApiFixture _api;

    public ModerationControllerTests(ModerationApiFixture api)
    {
        _api = api;
    }

    [Fact]
    public async Task Member_can_block_and_unblock_another_member()
    {
        var (maple, kojoId, room) = await CreateSharedRoomAsync();

        var blocked = await maple.PostAsync(Path(room, kojoId, "block"), null);
        var afterBlock = await CountBlocksAsync(kojoId);
        var unblocked = await maple.DeleteAsync($"/api/blocks/{kojoId}");

        Assert.Equal(HttpStatusCode.NoContent, blocked.StatusCode);
        Assert.Empty(await blocked.Content.ReadAsStringAsync());
        Assert.Equal(1, afterBlock);
        Assert.Equal(HttpStatusCode.NoContent, unblocked.StatusCode);
        Assert.Empty(await unblocked.Content.ReadAsStringAsync());
        Assert.Equal(0, await CountBlocksAsync(kojoId));
    }

    [Fact]
    public async Task Member_can_mute_and_unmute_another_member()
    {
        var (maple, kojoId, room) = await CreateSharedRoomAsync();

        var muted = await maple.PostAsync(Path(room, kojoId, "mute"), null);
        var afterMute = await CountMutesAsync(kojoId);
        var unmuted = await maple.DeleteAsync(Path(room, kojoId, "mute"));

        Assert.Equal(HttpStatusCode.NoContent, muted.StatusCode);
        Assert.Empty(await muted.Content.ReadAsStringAsync());
        Assert.Equal(1, afterMute);
        Assert.Equal(HttpStatusCode.NoContent, unmuted.StatusCode);
        Assert.Empty(await unmuted.Content.ReadAsStringAsync());
        Assert.Equal(0, await CountMutesAsync(kojoId));
    }

    [Fact]
    public async Task Unblock_works_after_the_blocker_leaves_the_room()
    {
        var (maple, kojoId, room) = await CreateSharedRoomAsync();
        await maple.PostAsync(Path(room, kojoId, "block"), null);
        var left = await maple.PostAsync($"/api/rooms/{room}/leave", null);

        var unblocked = await maple.DeleteAsync($"/api/blocks/{kojoId}");

        Assert.Equal(HttpStatusCode.NoContent, left.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, unblocked.StatusCode);
        Assert.Equal(0, await CountBlocksAsync(kojoId));
    }

    [Fact]
    public async Task Unblock_response_is_the_same_whether_or_not_the_guest_exists()
    {
        var (maple, kojoId, room) = await CreateSharedRoomAsync();
        var (_, nellId) = await _api.OnboardAsync("Nell");
        await maple.PostAsync(Path(room, kojoId, "block"), null);

        var blocked = await DescribeAsync(await maple.DeleteAsync($"/api/blocks/{kojoId}"));
        var notBlocked = await DescribeAsync(await maple.DeleteAsync($"/api/blocks/{nellId}"));
        var unknown = await DescribeAsync(await maple.DeleteAsync("/api/blocks/gst_unknown"));

        Assert.StartsWith("NoContent", blocked);
        Assert.Equal(blocked, notBlocked);
        Assert.Equal(blocked, unknown);
    }

    [Fact]
    public async Task Guest_cannot_remove_a_block_someone_else_made()
    {
        var (maple, kojoId, room) = await CreateSharedRoomAsync();
        var (nell, _) = await _api.OnboardAsync("Nell");
        await maple.PostAsync(Path(room, kojoId, "block"), null);

        var response = await nell.DeleteAsync($"/api/blocks/{kojoId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(1, await CountBlocksAsync(kojoId));
    }

    [Theory]
    [InlineData("POST", "block")]
    [InlineData("POST", "mute")]
    [InlineData("DELETE", "mute")]
    public async Task Both_guests_must_be_in_the_room(string method, string action)
    {
        var (maple, kojoId, room) = await CreateSharedRoomAsync();
        var (nell, nellId) = await _api.OnboardAsync("Nell");

        var outsideCaller = await SendAsync(nell, method, Path(room, kojoId, action));
        var outsideTarget = await SendAsync(maple, method, Path(room, nellId, action));
        var unknownTarget = await SendAsync(maple, method, Path(room, "gst_unknown", action));

        await AssertProblemAsync(outsideCaller, HttpStatusCode.NotFound, "Room was not found.");
        await AssertProblemAsync(
            outsideTarget,
            HttpStatusCode.NotFound,
            "Participant was not found."
        );
        await AssertProblemAsync(
            unknownTarget,
            HttpStatusCode.NotFound,
            "Participant was not found."
        );
    }

    [Fact]
    public async Task Internal_guest_id_is_not_accepted_or_returned()
    {
        var (maple, kojoId, room) = await CreateSharedRoomAsync();
        var internalId = await QueryAsync(context =>
            context
                .GuestSessions.Where(guest => guest.PublicId == kojoId)
                .Select(guest => guest.Id)
                .SingleAsync()
        );

        var response = await maple.PostAsync(Path(room, internalId.ToString(), "block"), null);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "Participant was not found.");
        Assert.DoesNotContain(
            internalId.ToString(),
            await response.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase
        );
    }

    [Theory]
    [InlineData("block", "Guests cannot block themselves.")]
    [InlineData("mute", "Guests cannot mute themselves.")]
    public async Task Guest_cannot_target_themselves(string action, string expectedTitle)
    {
        var (maple, mapleId) = await _api.OnboardAsync("Maple");
        var room = await ModerationApiFixture.CreateRoomAsync(maple);

        var response = await maple.PostAsync(Path(room, mapleId, action), null);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, expectedTitle);
    }

    [Fact]
    public async Task Concurrent_repeats_all_succeed_and_store_one_record()
    {
        var (maple, kojoId, room) = await CreateSharedRoomAsync();

        var responses = await Task.WhenAll(
            Enumerable
                .Range(0, 6)
                .SelectMany(_ =>
                    new[]
                    {
                        maple.PostAsync(Path(room, kojoId, "block"), null),
                        maple.PostAsync(Path(room, kojoId, "mute"), null),
                    }
                )
        );

        Assert.All(
            responses,
            response => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode)
        );
        Assert.Equal(1, await CountBlocksAsync(kojoId));
        Assert.Equal(1, await CountMutesAsync(kojoId));
    }

    [Fact]
    public async Task Missing_session_is_rejected()
    {
        var (_, kojoId, room) = await CreateSharedRoomAsync();
        var stranger = await _api.CreateClientAsync();

        var block = await stranger.PostAsync(Path(room, kojoId, "block"), null);
        var unblock = await stranger.DeleteAsync($"/api/blocks/{kojoId}");

        Assert.Equal(HttpStatusCode.Unauthorized, block.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unblock.StatusCode);
    }

    [Fact]
    public async Task Missing_csrf_token_is_rejected()
    {
        var (maple, kojoId, room) = await CreateSharedRoomAsync();
        maple.DefaultRequestHeaders.Remove(GuestCsrf.HeaderName);

        var response = await maple.DeleteAsync(Path(room, kojoId, "mute"));

        await AssertProblemAsync(
            response,
            HttpStatusCode.BadRequest,
            "CSRF token is missing or invalid."
        );
    }

    [Fact]
    public async Task Requests_over_the_room_write_limit_are_rejected()
    {
        var limited = new ModerationApiFixture { RoomWritePermitLimit = 2 };
        await limited.InitializeAsync();
        try
        {
            var (maple, _) = await limited.OnboardAsync("Maple");
            var (kojo, kojoId) = await limited.OnboardAsync("Kojo");
            var room = await ModerationApiFixture.CreateRoomAsync(maple);
            await ModerationApiFixture.JoinAsync(kojo, room);

            var allowed = await maple.PostAsync(Path(room, kojoId, "block"), null);
            var rejected = await maple.PostAsync(Path(room, kojoId, "mute"), null);
            var rejectedUnblock = await maple.DeleteAsync($"/api/blocks/{kojoId}");

            Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, rejectedUnblock.StatusCode);
        }
        finally
        {
            await limited.DisposeAsync();
        }
    }

    private async Task<(HttpClient Maple, string KojoId, string Room)> CreateSharedRoomAsync()
    {
        var (maple, _) = await _api.OnboardAsync("Maple");
        var (kojo, kojoId) = await _api.OnboardAsync("Kojo");
        var room = await ModerationApiFixture.CreateRoomAsync(maple);
        await ModerationApiFixture.JoinAsync(kojo, room);
        return (maple, kojoId, room);
    }

    private Task<int> CountBlocksAsync(string blockedPublicId) =>
        QueryAsync(context =>
            context.UserBlocks.CountAsync(block =>
                context.GuestSessions.Any(guest =>
                    guest.Id == block.BlockedGuestSessionId && guest.PublicId == blockedPublicId
                )
            )
        );

    private Task<int> CountMutesAsync(string mutedPublicId) =>
        QueryAsync(context =>
            context.UserMutes.CountAsync(mute =>
                context.GuestSessions.Any(guest =>
                    guest.Id == mute.MutedGuestSessionId && guest.PublicId == mutedPublicId
                )
            )
        );

    private async Task<T> QueryAsync<T>(Func<HuddleDbContext, Task<T>> query)
    {
        await using var scope = _api.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<HuddleDbContext>());
    }

    private static string Path(string room, string guest, string action) =>
        $"/api/rooms/{room}/participants/{guest}/{action}";

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        string method,
        string path
    ) => client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

    private static async Task<string> DescribeAsync(HttpResponseMessage response) =>
        $"{response.StatusCode}\n{response.Headers}{response.Content.Headers}"
        + await response.Content.ReadAsStringAsync();

    private static async Task AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode status,
        string title
    )
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Contains($"\"{title}\"", await response.Content.ReadAsStringAsync());
    }
}
