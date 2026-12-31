using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using API.Guests;
using API.Tests.Guests;
using Application.Chat.Core;
using Application.Guests.Core;
using Application.Matchmaking.Core;
using Application.Rooms.Core;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace API.Tests.Performance;

public class BaselinePerformanceTests : IAsyncLifetime
{
    private readonly ITestOutputHelper _output;
    private GuestSessionApiFactory _factory = null!;

    public BaselinePerformanceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    public Task InitializeAsync()
    {
        _factory = new GuestSessionApiFactory();
        return _factory.InitializeAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Lobby_reads_record_a_baseline()
    {
        var guest = await OnboardAsync("Maple", "fox");
        await guest.Client.PostAsync("/api/presence/heartbeat", null);
        await MeasureAsync(() => guest.Client.GetAsync("/api/rooms"));
        await MeasureAsync(() => guest.Client.GetAsync("/api/presence"));

        var rooms = await SampleAsync(20, () => guest.Client.GetAsync("/api/rooms"));
        var presence = await SampleAsync(20, () => guest.Client.GetAsync("/api/presence"));

        Record("lobby.rooms", rooms);
        Record("lobby.presence", presence);
        Assert.True(Percentile(rooms, 0.95) < 2000, "Lobby room listing p95 exceeded 2s.");
        Assert.True(Percentile(presence, 0.95) < 2000, "Lobby presence listing p95 exceeded 2s.");
    }

    [Fact]
    public async Task Chat_roundtrip_records_a_baseline()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await using var hostHub = await ConnectAsync(host);
        await using var guestHub = await ConnectAsync(guest);
        await hostHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);
        await guestHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);

        await ChatRoundtripAsync(hostHub, guestHub, created.PublicId, "warmup");
        var samples = new List<double>();
        for (var index = 0; index < 20; index++)
        {
            samples.Add(
                await ChatRoundtripAsync(hostHub, guestHub, created.PublicId, $"msg-{index}")
            );
        }

        Record("chat.roundtrip", samples);
        Assert.True(Percentile(samples, 0.95) < 2000, "Chat roundtrip p95 exceeded 2s.");
    }

    [Fact]
    public async Task Matchmaking_pair_records_a_baseline()
    {
        var samples = new List<double>();
        for (var index = 0; index < 20; index++)
        {
            var first = await OnboardAsync($"Ann{index}", "fox");
            var second = await OnboardAsync($"Ben{index}", "bear");
            var watch = Stopwatch.StartNew();
            await QuickAsync(first.Client, "trivia");
            await QuickAsync(second.Client, "trivia");
            await WaitForMatchAsync(first.Client);
            await WaitForMatchAsync(second.Client);
            watch.Stop();
            samples.Add(watch.Elapsed.TotalMilliseconds);
        }

        Record("matchmaking.pair", samples);
        Assert.True(Percentile(samples, 0.95) < 12_000, "Matchmaking pair p95 exceeded 12s.");
    }

    private async Task<double> ChatRoundtripAsync(
        HubConnection sender,
        HubConnection receiver,
        string roomPublicId,
        string body
    )
    {
        var received = new TaskCompletionSource<ChatMessageView>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        void Handler(ChatMessageView message)
        {
            if (message.Body == body)
            {
                received.TrySetResult(message);
            }
        }

        receiver.On("MessageReceived", (Action<ChatMessageView>)Handler);
        var watch = Stopwatch.StartNew();
        await sender.InvokeAsync<ChatMessageView>("SendMessage", roomPublicId, body);
        var completed = await Task.WhenAny(received.Task, Task.Delay(2000));
        watch.Stop();
        receiver.Remove("MessageReceived");
        Assert.Same(received.Task, completed);
        return watch.Elapsed.TotalMilliseconds;
    }

    private static async Task<double> MeasureAsync(Func<Task<HttpResponseMessage>> action)
    {
        var watch = Stopwatch.StartNew();
        var response = await action();
        watch.Stop();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return watch.Elapsed.TotalMilliseconds;
    }

    private static async Task<List<double>> SampleAsync(
        int count,
        Func<Task<HttpResponseMessage>> action
    )
    {
        var samples = new List<double>(count);
        for (var index = 0; index < count; index++)
        {
            samples.Add(await MeasureAsync(action));
        }

        return samples;
    }

    private void Record(string name, IReadOnlyList<double> samples)
    {
        var line =
            $"{name} n={samples.Count} min={samples.Min():0.0}ms median={Percentile(samples, 0.5):0.0}ms p95={Percentile(samples, 0.95):0.0}ms max={samples.Max():0.0}ms";
        _output.WriteLine(line);
        Console.WriteLine(line);
    }

    private static double Percentile(IReadOnlyList<double> samples, double percentile)
    {
        var ordered = samples.OrderBy(value => value).ToArray();
        var index = Math.Clamp((int)Math.Ceiling(percentile * ordered.Length) - 1, 0, ordered.Length - 1);
        return ordered[index];
    }

    private async Task<MatchTicketView> WaitForMatchAsync(HttpClient client)
    {
        var deadline = DateTime.UtcNow.AddSeconds(12);
        while (DateTime.UtcNow < deadline)
        {
            var ticket = await client.GetFromJsonAsync<MatchTicketView>(
                "/api/matchmaking/tickets/current"
            );
            if (ticket?.Status == "matched" && ticket.RoomPublicId is not null)
            {
                return ticket;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException("Match was not formed.");
    }

    private static async Task QuickAsync(HttpClient client, string activity)
    {
        var response = await client.PostAsync(
            "/api/matchmaking/quick",
            JsonBody(new QuickMatchRequest(activity, null))
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<HubConnection> ConnectAsync(GuestClient guest)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(
                new Uri(_factory.Server.BaseAddress!, "/hubs/room"),
                options =>
                {
                    options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                    options.Transports = HttpTransportType.LongPolling;
                    options.Headers["Cookie"] =
                        $"{GuestSessionCookie.Name}={guest.GuestCookie}; {GuestCsrf.CookieName}={guest.CsrfCookie}";
                    options.Headers[GuestCsrf.HeaderName] = guest.CsrfToken;
                    options.Headers["Origin"] = AllowedOrigin();
                }
            )
            .Build();
        await connection.StartAsync();
        return connection;
    }

    private string AllowedOrigin()
    {
        var configuration = _factory.Services.GetRequiredService<IConfiguration>();
        return configuration["WEB_BASE_URL"] ?? configuration["Web:Origin"] ?? "http://localhost:3000";
    }

    private async Task<GuestClient> OnboardAsync(string nickname, string avatarId)
    {
        var client = _factory.CreateClient();
        var csrfResponse = await client.GetAsync("/api/guest/csrf");
        var csrf = JsonSerializer.Deserialize<GuestCsrfToken>(
            await csrfResponse.Content.ReadAsStringAsync(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );
        Assert.NotNull(csrf);
        client.DefaultRequestHeaders.Add(GuestCsrf.HeaderName, csrf.Token);
        var created = await client.PostAsync("/api/guest/create-session", null);
        var guestCookie = ReadCookieValue(
            ReadSetCookie(created, GuestSessionCookie.Name),
            GuestSessionCookie.Name
        );
        var csrfCookie = ReadCookieValue(
            ReadSetCookie(csrfResponse, GuestCsrf.CookieName),
            GuestCsrf.CookieName
        );
        await client.PostAsync("/api/guest/attest-age", null);
        var profile = await client.PatchAsync(
            "/api/guest/update-profile",
            JsonBody(new GuestProfileUpdate(nickname, avatarId))
        );
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        return new GuestClient(client, guestCookie, csrfCookie, csrf.Token);
    }

    private async Task<CreatedRoom> CreateRoomAsync(
        GuestClient guest,
        string title,
        string type,
        int capacity
    )
    {
        var response = await guest.Client.PostAsync(
            "/api/rooms",
            JsonBody(new CreateRoomRequest(title, type, capacity))
        );
        var created = await response.Content.ReadFromJsonAsync<CreatedRoom>();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(created);
        return created;
    }

    private static StringContent JsonBody(object value) =>
        new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");

    private static string ReadSetCookie(HttpResponseMessage response, string name)
    {
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var values));
        return Assert.Single(
            values,
            value => value.StartsWith($"{name}=", StringComparison.Ordinal)
        );
    }

    private static string ReadCookieValue(string setCookie, string name)
    {
        var start = name.Length + 1;
        var end = setCookie.IndexOf(';', start);
        return end < 0 ? setCookie[start..] : setCookie[start..end];
    }

    private sealed record GuestClient(
        HttpClient Client,
        string GuestCookie,
        string CsrfCookie,
        string CsrfToken
    );
}
