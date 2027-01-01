using System.Collections.Concurrent;
using System.Net;
using Application.Chat.Core;
using Microsoft.AspNetCore.SignalR.Client;

namespace API.Tests.Moderation;

public class HiddenChatTests : IClassFixture<ModerationApiFixture>
{
    private static readonly TimeSpan DeliveryTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(300);

    private readonly ModerationApiFixture _api;

    public HiddenChatTests(ModerationApiFixture api)
    {
        _api = api;
    }

    [Theory]
    [InlineData("block")]
    [InlineData("mute")]
    public async Task Live_messages_are_hidden_until_the_block_or_mute_is_removed(string action)
    {
        await using var room = await OpenRoomAsync();
        await room.HideKojoAsync(action);

        var sent = await room.Kojo.SendAsync(room.PublicId, "hidden");
        await room.Nell.WaitForMessageAsync("hidden");
        await room.Kojo.WaitForMessageAsync("hidden");
        await room.Maple.SendAsync(room.PublicId, "from maple");
        await room.Kojo.WaitForMessageAsync("from maple");
        await room.ShowKojoAsync(action);
        await room.Kojo.SendAsync(room.PublicId, "visible again");
        await room.Maple.WaitForMessageAsync("visible again");
        await Task.Delay(SettleTime);

        Assert.Equal("hidden", sent.Body);
        Assert.DoesNotContain(room.Maple.Messages, message => message.Body == "hidden");
    }

    [Theory]
    [InlineData("block")]
    [InlineData("mute")]
    public async Task Typing_is_hidden_live_and_in_the_snapshot(string action)
    {
        await using var room = await OpenRoomAsync();
        await room.HideKojoAsync(action);

        await room.Kojo.Hub.InvokeAsync("StartTyping", room.PublicId);
        await room.Nell.WaitForTypingAsync(room.Kojo.PublicId);
        await Task.Delay(SettleTime);
        var mapleSnapshot = await room.Maple.GetSnapshotAsync(room.PublicId);
        var nellSnapshot = await room.Nell.GetSnapshotAsync(room.PublicId);

        Assert.Empty(room.Maple.Typing);
        Assert.Empty(room.Kojo.Typing);
        Assert.Empty(mapleSnapshot.Typing);
        Assert.Equal(room.Kojo.PublicId, Assert.Single(nellSnapshot.Typing).PublicId);
    }

    [Theory]
    [InlineData("block")]
    [InlineData("mute")]
    public async Task History_is_hidden_only_from_the_guest_who_hid_the_sender(string action)
    {
        await using var room = await OpenRoomAsync();
        await room.Kojo.SendAsync(room.PublicId, "before");
        await room.Maple.SendAsync(room.PublicId, "from maple");
        await room.HideKojoAsync(action);
        await room.Kojo.SendAsync(room.PublicId, "after");

        var maple = await room.Maple.GetSnapshotAsync(room.PublicId);
        var kojo = await room.Kojo.GetSnapshotAsync(room.PublicId);
        var nell = await room.Nell.GetSnapshotAsync(room.PublicId);
        await room.ShowKojoAsync(action);
        var mapleAgain = await room.Maple.GetSnapshotAsync(room.PublicId);

        string[] everything = ["before", "from maple", "after"];
        Assert.Equal(["from maple"], Bodies(maple));
        Assert.Equal(everything, Bodies(kojo));
        Assert.Equal(everything, Bodies(nell));
        Assert.Equal(everything, Bodies(mapleAgain));
        Assert.Contains(maple.Participants, person => person.PublicId == room.Kojo.PublicId);
        Assert.Contains(maple.Presence, person => person.PublicId == room.Kojo.PublicId);
    }

    [Theory]
    [InlineData("block", false)]
    [InlineData("mute", true)]
    public async Task Block_follows_the_guest_to_another_room_and_mute_does_not(
        string action,
        bool visibleInTheOtherRoom
    )
    {
        await using var room = await OpenRoomAsync();
        await room.HideKojoAsync(action);
        var otherRoom = await ModerationApiFixture.CreateRoomAsync(room.Nell.Client);
        foreach (var member in new[] { room.Maple, room.Kojo })
        {
            await ModerationApiFixture.JoinAsync(member.Client, otherRoom);
        }

        foreach (var member in new[] { room.Maple, room.Kojo, room.Nell })
        {
            await member.Hub.InvokeAsync<RoomSnapshot>("JoinRoom", otherRoom);
        }

        await room.Kojo.SendAsync(otherRoom, "other room");
        await room.Nell.WaitForMessageAsync("other room");
        await Task.Delay(SettleTime);
        var snapshot = await room.Maple.GetSnapshotAsync(otherRoom);

        Assert.Equal(
            visibleInTheOtherRoom,
            room.Maple.Messages.Any(message => message.Body == "other room")
        );
        Assert.Equal(visibleInTheOtherRoom, Bodies(snapshot).Contains("other room"));
    }

    private async Task<HiddenChatRoom> OpenRoomAsync()
    {
        var maple = await ConnectAsync("Maple");
        var kojo = await ConnectAsync("Kojo");
        var nell = await ConnectAsync("Nell");
        var room = await ModerationApiFixture.CreateRoomAsync(maple.Client);
        await ModerationApiFixture.JoinAsync(kojo.Client, room);
        await ModerationApiFixture.JoinAsync(nell.Client, room);
        foreach (var member in new[] { maple, kojo, nell })
        {
            await member.Hub.InvokeAsync<RoomSnapshot>("JoinRoom", room);
        }

        return new HiddenChatRoom(room, maple, kojo, nell);
    }

    private async Task<ChatMember> ConnectAsync(string nickname)
    {
        var cookies = new CookieContainer();
        var (client, publicId) = await _api.OnboardAsync(nickname, cookies);
        return new ChatMember(client, publicId, await _api.ConnectAsync(client, cookies));
    }

    private static IEnumerable<string> Bodies(RoomSnapshot snapshot) =>
        snapshot.Messages.Select(message => message.Body);

    private sealed record HiddenChatRoom(
        string PublicId,
        ChatMember Maple,
        ChatMember Kojo,
        ChatMember Nell
    ) : IAsyncDisposable
    {
        public async Task HideKojoAsync(string action) =>
            AssertNoContent(
                await Maple.Client.PostAsync(
                    $"/api/rooms/{PublicId}/participants/{Kojo.PublicId}/{action}",
                    null
                )
            );

        public async Task ShowKojoAsync(string action) =>
            AssertNoContent(
                await Maple.Client.DeleteAsync(
                    action == "block"
                        ? $"/api/blocks/{Kojo.PublicId}"
                        : $"/api/rooms/{PublicId}/participants/{Kojo.PublicId}/mute"
                )
            );

        public async ValueTask DisposeAsync()
        {
            foreach (var member in new[] { Maple, Kojo, Nell })
            {
                await member.Hub.DisposeAsync();
            }
        }

        private static void AssertNoContent(HttpResponseMessage response) =>
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private sealed class ChatMember
    {
        public ChatMember(HttpClient client, string publicId, HubConnection hub)
        {
            Client = client;
            PublicId = publicId;
            Hub = hub;
            hub.On<ChatMessageView>("MessageReceived", Messages.Enqueue);
            hub.On<TypingChanged>("TypingChanged", Typing.Enqueue);
        }

        public HttpClient Client { get; }
        public string PublicId { get; }
        public HubConnection Hub { get; }
        public ConcurrentQueue<ChatMessageView> Messages { get; } = new();
        public ConcurrentQueue<TypingChanged> Typing { get; } = new();

        public Task<ChatMessageView> SendAsync(string room, string body) =>
            Hub.InvokeAsync<ChatMessageView>("SendMessage", room, body);

        public Task<RoomSnapshot> GetSnapshotAsync(string room) =>
            Hub.InvokeAsync<RoomSnapshot>("GetSnapshot", room);

        public Task WaitForMessageAsync(string body) =>
            WaitAsync(() => Messages.Any(message => message.Body == body));

        public Task WaitForTypingAsync(string publicId) =>
            WaitAsync(() => Typing.Any(change => change.PublicId == publicId && change.Typing));

        private static async Task WaitAsync(Func<bool> condition)
        {
            using var timeout = new CancellationTokenSource(DeliveryTimeout);
            while (!condition())
            {
                await Task.Delay(20, timeout.Token);
            }
        }
    }
}
