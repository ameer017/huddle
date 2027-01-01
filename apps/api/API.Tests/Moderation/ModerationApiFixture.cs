using System.Net;
using System.Net.Http.Json;
using API.Guests;
using API.Tests.Guests;
using Application.Guests.Core;
using Application.Rooms.Core;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace API.Tests.Moderation;

public sealed class ModerationApiFixture : IAsyncLifetime
{
    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"huddle-moderation-api-{Guid.NewGuid():N}.db"
    );

    private GuestSessionApiFactory _factory = null!;
    private WebApplicationFactory<Program> _api = null!;

    public int RoomWritePermitLimit { get; init; } = 10_000;
    public IServiceProvider Services => _api.Services;

    public Task InitializeAsync()
    {
        _factory = new GuestSessionApiFactory { RoomWritePermitLimit = RoomWritePermitLimit };

        // Pooled connections keep the file open, which stops Windows from deleting it.
        _api = _factory.WithWebHostBuilder(builder =>
            builder.UseSetting(
                "ConnectionStrings:Sqlite",
                $"Data Source={_databasePath};Pooling=False"
            )
        );
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _api.DisposeAsync();
        await _factory.DisposeAsync();
        foreach (var path in new[] { _databasePath, $"{_databasePath}-shm", $"{_databasePath}-wal" })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    public async Task<HttpClient> CreateClientAsync()
    {
        var client = _api.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false,
                HandleCookies = true,
            }
        );
        var csrf = await client.GetFromJsonAsync<GuestCsrfToken>("/api/guest/csrf");
        client.DefaultRequestHeaders.Add(GuestCsrf.HeaderName, csrf!.Token);
        return client;
    }

    public async Task<(HttpClient Client, string PublicId)> OnboardAsync(string nickname)
    {
        var client = await CreateClientAsync();
        await client.PostAsync("/api/guest/create-session", null);
        await client.PostAsync("/api/guest/attest-age", null);
        var response = await client.PatchAsJsonAsync(
            "/api/guest/update-profile",
            new GuestProfileUpdate(nickname, "fox")
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<GuestProfile>();
        return (client, profile!.PublicId);
    }

    public static async Task<string> CreateRoomAsync(HttpClient host)
    {
        var response = await host.PostAsJsonAsync(
            "/api/rooms",
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreatedRoom>())!.PublicId;
    }

    public static async Task JoinAsync(HttpClient guest, string room)
    {
        var response = await guest.PostAsync($"/api/rooms/{room}/join", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
