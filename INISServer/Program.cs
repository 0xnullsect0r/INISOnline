using System.Text;
using InisServer.Auth;
using InisServer.Data;
using InisServer.Endpoints;
using InisServer.Game;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

// Container healthcheck: `dotnet INISServer.dll --healthcheck` probes /health on the local
// listener and exits 0/1. The runtime image has no wget/curl, so the binary checks itself.
if (args.Contains("--healthcheck"))
{
    var port = Environment.GetEnvironmentVariable("INIS_HEALTH_PORT") ?? "8080";
    try
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var res = await http.GetAsync($"http://127.0.0.1:{port}/health");
        return res.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);

// ---- Configuration ----
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.SigningKey))
    jwt.SigningKey = builder.Configuration["JWT_SIGNING_KEY"]
        ?? "dev-only-insecure-signing-key-change-me-please-32+chars";
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<JwtTokenService>();

// ---- Persistence (PostgreSQL) ----
var connString = builder.Configuration.GetConnectionString("Postgres")
    ?? builder.Configuration["POSTGRES_CONNECTION"]
    ?? "Host=postgres;Port=5432;Database=inis;Username=inis;Password=inis";
builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connString));

// ---- Authoritative game sessions ----
builder.Services.AddSingleton<GameSessionManager>();

// ---- Auth ----
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        // Keep JWT claim names verbatim ("sub", "unique_name") rather than remapping them to
        // the long XML claim-type URIs, so endpoints can read FindFirstValue("sub") directly.
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            NameClaimType = "unique_name",
        };
        // Allow the access token on the game WebSocket via ?access_token=...
        o.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                var token = ctx.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) && ctx.HttpContext.Request.Path.StartsWithSegments("/ws"))
                    ctx.Token = token;
                return Task.CompletedTask;
            },
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddOpenApi();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.AllowAnyHeader().AllowAnyMethod().SetIsOriginAllowed(_ => true).AllowCredentials()));

var app = builder.Build();

// Initialize the schema at startup (single-instance deployment). Production applies versioned
// EF migrations; the integration-test host uses a provider (Sqlite) for which it just creates
// the schema from the model.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsRelational() && db.Database.ProviderName!.Contains("Npgsql"))
        db.Database.Migrate();
    else
        db.Database.EnsureCreated();
}

// Behind the INIS website the server is mounted at /api (inis.aricummings.com/api/...).
// UsePathBase strips the prefix when present and leaves bare paths alone, so the legacy
// host (inis.nullsect0r.dev, root paths) keeps working for already-installed clients.
var pathBase = app.Configuration["PATH_BASE"] ?? "/api";
if (!string.IsNullOrEmpty(pathBase))
    app.UsePathBase(pathBase);

app.UseCors();
app.UseWebSockets();
app.UseAuthentication();
app.UseAuthorization();

// ---- API docs (Scalar over OpenAPI) ----
app.MapOpenApi();
app.MapScalarApiReference(o => o.WithTitle("INIS Server API"));

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapAuthEndpoints();
app.MapFriendsEndpoints();
app.MapLobbyEndpoints();
app.MapGameEndpoints();

app.Run();
return 0;

/// <summary>Exposed so the integration-test <c>WebApplicationFactory</c> can host the app.</summary>
public partial class Program;
