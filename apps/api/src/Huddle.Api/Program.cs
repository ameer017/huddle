using Huddle.Api.Health;
using Huddle.Api.Middleware;
using Huddle.Infrastructure;
using Huddle.Infrastructure.Configuration;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;

var repositoryRoot = LocalEnvironment.Load();

var builder = WebApplication.CreateBuilder(args);

if (repositoryRoot is not null)
{
    builder.Configuration.AddJsonFile(
        Path.Combine(repositoryRoot, "config", "logging.json"),
        optional: true,
        reloadOnChange: true);
}

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.TimestampFormat = "O";
    options.UseUtcTimestamp = true;
});

builder.Services.AddHuddleInfrastructure(builder.Configuration);
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        if (context.HttpContext.Items.TryGetValue(CorrelationIdMiddleware.ItemKey, out var correlationId)
            && correlationId is string correlationIdValue)
        {
            context.ProblemDetails.Extensions["correlationId"] = correlationIdValue;
        }
    };
});
builder.Services.AddCors(options =>
{
    var webOrigin = builder.Configuration["WEB_BASE_URL"] ?? "http://localhost:3000";
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(webOrigin)
            .AllowCredentials()
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages(async statusCodeContext =>
{
    var problemDetails = statusCodeContext.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
    await problemDetails.WriteAsync(new ProblemDetailsContext
    {
        HttpContext = statusCodeContext.HttpContext
    });
});
app.UseCors();

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = registration => registration.Name == "api",
    ResponseWriter = HealthResponseWriter.WriteAsync
});
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = HealthResponseWriter.WriteAsync
});

app.Run();

public partial class Program;
