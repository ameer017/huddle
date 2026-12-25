using API.Activities;
using API.Chat;
using API.Configuration;
using API.Guests;
using API.Health;
using API.Matchmaking;
using API.RateLimiting;
using Application;
using Application.Activities.Core;
using Application.Matchmaking.Core;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;

LocalEnvironment.Load();

var builder = WebApplication.CreateBuilder(args);

var webOrigin = builder.Configuration["WEB_BASE_URL"] ?? builder.Configuration["Web:Origin"];
var redis = builder.Configuration.GetConnectionString("Redis");

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GuestSessionExceptionHandler>();
builder.Services.AddProxyHeaders();
builder.Services.AddApiRateLimiting(builder.Configuration);
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddSingleton<RoomHubRateLimitFilter>();
builder.Services.AddSingleton<RoomHubNotifier>();
builder.Services.AddSingleton<IMatchNotifier, LobbyHubNotifier>();
builder.Services.RemoveAll<IActivityNotifier>();
builder.Services.AddSingleton<IActivityNotifier, ActivityHubNotifier>();
builder.Services.AddHostedService<MatchmakingWorker>();
builder.Services.AddHostedService<ActivityWorker>();
builder.Services.AddSingleton<RoomPresenceHeartbeat>();
builder.Services.AddHostedService(provider =>
    provider.GetRequiredService<RoomPresenceHeartbeat>()
);

var signalR = builder.Services.AddSignalR(options =>
{
    options.AddFilter<RoomHubRateLimitFilter>();
    options.MaximumReceiveMessageSize = 4 * 1024;
});
if (!string.IsNullOrWhiteSpace(redis))
{
    signalR.AddStackExchangeRedis(redis, options =>
    {
        options.Configuration.AbortOnConnectFail = false;
        options.Configuration.ChannelPrefix = RedisChannel.Literal("huddle");
    });
}

if (!string.IsNullOrWhiteSpace(webOrigin))
{
    builder.Services.AddCors(options =>
    {
        options.AddDefaultPolicy(policy =>
            policy.WithOrigins(webOrigin).AllowAnyHeader().AllowAnyMethod().AllowCredentials()
        );
    });
}

var app = builder.Build();

app.UseExceptionHandler();
app.UseProxyHeaders();
app.UseMiddleware<GuestSecurityHeadersMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

try
{
    await app.Services.InitializeDatabaseAsync(
        seedDevelopmentData: app.Environment.IsDevelopment()
    );
}
catch (Exception ex) when (app.Environment.IsDevelopment())
{
    Console.WriteLine($"Seeding failed: {ex.Message}");
}

app.UseHttpsRedirection();

if (!string.IsNullOrWhiteSpace(webOrigin))
{
    app.UseCors();
}

app.UseMiddleware<GuestHubOriginMiddleware>();
app.UseRateLimiter();
app.UseMiddleware<HubNegotiateRateLimitMiddleware>();
app.UseMiddleware<GuestCsrfMiddleware>();
app.UseMiddleware<GuestSessionMiddleware>();
app.UseAuthorization();

app.MapHealthChecks(
    "/health",
    new HealthCheckOptions { ResponseWriter = HealthResponseWriter.WriteAsync }
);
app.MapControllers();
app.MapHub<RoomHub>("/hubs/room");
app.MapHub<LobbyHub>("/hubs/lobby");
app.MapHub<ActivityHub>("/hubs/activity");

app.Run();

public partial class Program;
