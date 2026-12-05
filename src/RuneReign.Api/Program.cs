using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using RuneReign.Api;
using RuneReign.Domain;

var builder = WebApplication.CreateBuilder(args);
// GameRules.json only seeds the database on first start. After that the database is the source of truth.
var seedRules = ContentStore.ReadSeedRules(Path.Combine(AppContext.BaseDirectory, "GameRules.json"));

DatabaseSetup.UsePlainTimestamps();
var connection = DatabaseSetup.PostgresConnection(builder.Configuration);
var sqliteConnection = builder.Configuration.GetConnectionString("Sqlite") ?? "Data Source=runereign.db";
if (connection is not null)
{
    builder.Services.AddDbContext<RuneDbContext>(options => options.UseNpgsql(connection));
}
else
{
    builder.Services.AddDbContext<RuneDbContext>(options => options.UseSqlite(sqliteConnection));
}

var jwtKey = builder.Configuration["Jwt:Key"] ?? "development-only-change-this-jwt-key-32-chars";
// A hosted game must sign logins with its own secret, or anyone could forge one with the public development key.
if (!builder.Environment.IsDevelopment() && (jwtKey.StartsWith("development-only") || jwtKey.Length < 32))
    throw new InvalidOperationException("Set Jwt__Key to a random secret of at least 32 characters before hosting the game.");
// Rules and settings come from the database and are reloaded when an admin saves a change.
builder.Services.AddTransient(_ => LiveConfig.Rules);
builder.Services.AddTransient(_ => LiveConfig.Server);
builder.Services.AddSingleton<IPasswordHasher<Player>, PasswordHasher<Player>>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateIssuer = false,
        ValidateAudience = false,
        ClockSkew = TimeSpan.FromMinutes(1)
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = Sessions.Validate,
        // Browsers cannot put headers on a WebSocket, so the live connection sends its login as ?access_token=.
        // Only the hub reads it from there; every REST endpoint still needs the Authorization header.
        OnMessageReceived = context =>
        {
            var queryToken = context.Request.Query["access_token"].ToString();
            if (queryToken.Length > 0 && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                context.Token = queryToken;
            return Task.CompletedTask;
        }
    };
});
Sessions.Configure(jwtKey);
builder.Services.AddAuthorization();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHostedService<WheelWorker>();
// Live updates: the hub pushes "changed" hints, and the sweep resolves PvP turns whose timer ran out.
builder.Services.AddSignalR();
builder.Services.AddSingleton<GameEvents>();
builder.Services.AddHostedService<TurnSweeper>();
// The game's pages are served from another site, and its REST calls go through that site's proxy, which cannot carry
// a WebSocket. So the browser opens the live connection straight to this server. Any site may: the login travels in
// the URL, not in a cookie, so another site cannot borrow a player's session through it.
builder.Services.AddCors(options => options.AddPolicy("live", policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));
// Web push notifications: queued by the game and sent in the background (see Push.cs).
builder.Services.AddSingleton<IPushSender, WebPushSender>();
builder.Services.AddSingleton<IGoogleTokenValidator, GoogleTokenValidator>();
builder.Services.AddHttpClient<IMailer, BrevoMailer>(client => client.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddHostedService<PushWorker>();
// Limits how fast one address can try to log in or make accounts, so passwords cannot be guessed at speed.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsync("{\"error\":{\"code\":\"too_many_requests\",\"message\":\"Too many attempts. Wait a minute and try again.\"}}", token);
    };
    options.AddPolicy("login", http => RateLimitPartition.GetFixedWindowLimiter(LoginGuard.ClientAddress(http),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("register", http => RateLimitPartition.GetFixedWindowLimiter(LoginGuard.ClientAddress(http),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
});

var app = builder.Build();
ClientAddresses.Options = ClientAddressOptions.From(app.Configuration);
if (!app.Environment.IsDevelopment() && ClientAddresses.Options.ProxySecret is null)
    app.Logger.LogWarning("Network:ProxySecret is not set, so login and sign-up limits trust X-Forwarded-For from anyone. Set it here and PROXY_SECRET on the front end (see DEPLOY.md).");
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
// Lets the host check the server is up without touching the database.
app.MapGet("/api/v1/health", () => Results.Ok(new { status = "ok" }));
// Public: the game checks this every minute for maintenance and its warning banner.
app.MapGet("/api/v1/status", () => Results.Ok(Maintenance.Status()));
// The game itself is the Next.js front end. Opening the server's own address shows a short note instead of a page.
app.MapGet("/", () => Results.Text("Rune Duel game server is running. Play the game on the front-end site.", "text/plain"));
app.UseRateLimiter();
app.UseCors();
app.UseAuthentication();
app.Use(Push.TrackVisibility);
app.UseMaintenance();
app.UseAuthorization();
if (connection is not null)
{
    using var migrationScope = app.Services.CreateScope();
    migrationScope.ServiceProvider.GetRequiredService<RuneDbContext>().Database.Migrate();
}
else
{
    using var developmentScope = app.Services.CreateScope();
    var developmentDb = developmentScope.ServiceProvider.GetRequiredService<RuneDbContext>();
    developmentDb.Database.EnsureCreated();
    SqliteSchema.EnsureSqliteSchema(developmentDb);
}
using (var seedScope = app.Services.CreateScope())
{
    var seedDb = seedScope.ServiceProvider.GetRequiredService<RuneDbContext>();
    ContentStore.Seed(seedDb, seedRules);
    Forge.Seed(seedDb);
    Materials.Seed(seedDb);
    LiveConfig.Reload(seedDb, seedRules);
    // Admin:Users (comma separated usernames) are the accounts that can open the admin page.
    var adminNames = (app.Configuration["Admin:Users"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(x => x.ToLowerInvariant()).ToHashSet();
    if (adminNames.Count > 0)
    {
        foreach (var admin in seedDb.Players.Where(x => adminNames.Contains(x.Username.ToLower())).ToList()) admin.IsAdmin = true;
        seedDb.SaveChanges();
    }
}

app.MapRealmEndpoints();
app.MapAdminEndpoints(seedRules);
app.MapFriendEndpoints();
app.MapProfileEndpoints();
app.MapForgeEndpoints();
app.MapAccountEndpoints();
app.MapAccountRecovery();
app.MapGoogleLogin();
app.MapMatchmakingEndpoints();
app.MapCombatEndpoints();
app.MapTowerEndpoints();
app.MapMatchHistoryEndpoints();
app.MapChallengeEndpoints();
app.MapTestEndpoints();
app.MapHub<GameHub>(GameHub.Path).RequireCors("live");
app.MapPushEndpoints();

app.Run();

// Lets the API tests start this app in memory.
public partial class Program;
