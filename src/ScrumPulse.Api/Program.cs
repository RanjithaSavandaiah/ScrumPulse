using Microsoft.Extensions.FileProviders;
using ScrumPulse.AI;
using ScrumPulse.Api;
using ScrumPulse.Api.Middleware;
using ScrumPulse.Api.Security;
using ScrumPulse.Api.Startup;
using ScrumPulse.Infrastructure;
using ScrumPulse.Infrastructure.Demo;
using ScrumPulse.Infrastructure.Persistence;

// Render has a low limit for file watchers.
Environment.SetEnvironmentVariable("DOTNET_USE_POLLING_FILE_WATCHER", "true");
Environment.SetEnvironmentVariable("DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE", "false");

// Lets Npgsql accept dates without a time zone.
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.WebHost.ConfigureKestrel(serverOptions =>
{
    serverOptions.AddServerHeader = false;
    // Endpoints that take a file allow more with [RequestSizeLimit].
    serverOptions.Limits.MaxRequestBodySize = 1024 * 1024;
});

var wwwrootPath = WebRootLocator.Find(builder.Environment.ContentRootPath, Directory.GetCurrentDirectory());

builder.Services.AddControllers()
    .AddJsonOptions(jsonOptions =>
    {
        jsonOptions.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        jsonOptions.JsonSerializerOptions.Converters.Add(new ScrumPulse.Api.UtcDateTimeConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(swaggerGenOptions =>
{
    swaggerGenOptions.SwaggerDoc("v1", new()
    {
        Title = "ScrumPulse API",
        Version = "v1",
        Description = "Standups, work items, reviews, blockers and leave of Scrum teams."
    });
});

builder.AddTelemetry();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddAiServices(builder.Configuration);

var sessionSigningKey = builder.Services.AddSessionSecurity(
    builder.Configuration,
    builder.Environment.IsDevelopment());

var companySignIn = CompanySignIn.Read(builder.Configuration);
builder.Services.AddSessionAuthentication(sessionSigningKey);
builder.Services.AddCompanySignIn(companySignIn);
builder.Services.AddSingleton<ScrumMasterPin>();
builder.Services.AddOptions<ScrumMasterOptions>().Configure<IConfiguration>((options, configuration) =>
    options.Pin = configuration["SM_PIN"] ?? configuration["Auth:ScrumMasterPin"]);

builder.Services.AddRateLimits(builder.Environment.IsDevelopment());
builder.Services.AddResponseHandling(builder.Configuration, builder.Environment.IsDevelopment());

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database");

var app = builder.Build();

if (sessionSigningKey.IsEphemeral)
{
    app.Logger.LogWarning(
        "SESSION_SIGNING_KEY is not set. A throwaway key was generated, so every session ends " +
        "when this process restarts. Set the variable before deploying.");
}

if (companySignIn.Problem is { } problem)
{
    app.Logger.LogError("Sign-in with company accounts stays off: {Problem}", problem);
}

app.UseProxyHeaders();
await app.InitializeDatabaseAsync();

// Logging comes first, so it sees the final status, also of an error. The exception handler catches errors of all others.
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseMiddleware<GlobalExceptionHandlerMiddleware>();

var fileProvider = new PhysicalFileProvider(wwwrootPath);
app.UseMiddleware<SecurityHeadersMiddleware>(PublicSite.InlineScriptHashes(fileProvider));

app.UseResponseCompression();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(swaggerUiOptions =>
    {
        swaggerUiOptions.SwaggerEndpoint("/swagger/v1/swagger.json", "ScrumPulse API v1");
        swaggerUiOptions.RoutePrefix = "swagger";
    });
}

var corsPolicy = app.Environment.IsDevelopment() ? "Development" : "Production";
app.UseCors(corsPolicy);

app.UsePrerenderedPages(fileProvider);

app.UseRouting();

// Before authentication, because a demo has its own session.
app.UseMiddleware<DemoMiddleware>();

app.UseAuthentication();

// After authentication because the AI limit is per squad, before authorization so rejected requests count too.
app.UseRateLimiter();

app.UseAuthorization();

app.UseMiddleware<SessionContextMiddleware>();

// Every instance has its own cache and only clears that one. With several, people would see old data.
if (!app.Configuration.GetValue<bool>("MultipleInstances"))
{
    app.UseMiddleware<SquadCacheInvalidationMiddleware>();
    app.UseOutputCache();
}

app.MapHealthChecks("/healthz").AllowAnonymous();
app.MapHealthChecks("/health").AllowAnonymous();

app.MapControllers();

app.MapPagesWithoutAFile(fileProvider);

app.Lifetime.ApplicationStarted.Register(() => app.Services.GetRequiredService<DemoSandboxes>().PrepareAsync());

var port = app.Configuration["PORT"] ?? "8080";
await app.RunAsync($"http://0.0.0.0:{port}");

public partial class Program;
