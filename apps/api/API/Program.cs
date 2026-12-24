using API.Configuration;
using API.Guests;
using API.Health;
using API.RateLimiting;
using Application;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

LocalEnvironment.Load();

var builder = WebApplication.CreateBuilder(args);

var webOrigin = builder.Configuration["WEB_BASE_URL"] ?? builder.Configuration["Web:Origin"];

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GuestSessionExceptionHandler>();
builder.Services.AddApiRateLimiting(builder.Configuration);
builder.Services.AddApplication(builder.Configuration);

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
app.UseMiddleware<GuestSecurityHeadersMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    try
    {
        await app.Services.InitializeDatabaseAsync(seedDevelopmentData: true);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Seeding failed: {ex.Message}");
    }
}

app.UseHttpsRedirection();

if (!string.IsNullOrWhiteSpace(webOrigin))
{
    app.UseCors();
}

app.UseRateLimiter();
app.UseMiddleware<GuestCsrfMiddleware>();
app.UseMiddleware<GuestSessionMiddleware>();
app.UseAuthorization();

app.MapHealthChecks(
    "/health",
    new HealthCheckOptions { ResponseWriter = HealthResponseWriter.WriteAsync }
);
app.MapControllers();

app.Run();

public partial class Program;
