using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

// Sign-up, login, the player's own account, class choice and the league table.
public static class AccountEndpoints
{
    public static void MapAccountEndpoints(this WebApplication app)
    {
        app.MapGet("/api/v1/classes", (GameRules r) => Results.Ok(r.Classes));

        app.MapPost("/api/v1/auth/register", async (RegisterRequest request, RuneDbContext db, IPasswordHasher<Player> hasher, IConfiguration config) =>
        {
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
                return ApiError("validation_error", "Username, email, and password are required.", 400);
            if (request.Password.Length < 8)
                return ApiError("validation_error", "Password must be at least 8 characters.", 400);
            // Names are unique whatever their capitals, so "wizzpa" cannot sit beside "Wizzpa".
            var wantedName = request.Username.Trim();
            if (wantedName.Length is < 3 or > 20 || !System.Text.RegularExpressions.Regex.IsMatch(wantedName, "^[A-Za-z0-9_]+$"))
                return ApiError("validation_error", "Usernames are 3-20 letters, numbers or underscores.", 400);
            if (await Moderation.UsernameProblem(db, wantedName) is { } nameProblem)
                return ApiError("name_not_allowed", nameProblem, 400);
            var wantedLower = wantedName.ToLowerInvariant();
            if (await db.Players.AnyAsync(x => x.Username.ToLower() == wantedLower || x.Email == request.Email.Trim().ToLowerInvariant()))
                return ApiError("account_exists", "Username or email is already in use.", 409);

            var player = new Player { Id = Guid.NewGuid(), Username = wantedName, Email = request.Email.Trim().ToLowerInvariant(), PasswordHash = "", CreatedAtUtc = DateTime.UtcNow, LastSeenAtUtc = DateTime.UtcNow };
            // A name listed in Admin:Users becomes an admin as soon as the account exists, with no restart needed.
            player.IsAdmin = (config["Admin:Users"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(x => string.Equals(x, player.Username, StringComparison.OrdinalIgnoreCase));
            player.PasswordHash = hasher.HashPassword(player, request.Password);
            db.Players.Add(player);
            await db.SaveChangesAsync();
            return Results.Ok(new { token = Sessions.CreateToken(player), needsClass = true });
        }).RequireRateLimiting("register");

        app.MapPost("/api/v1/auth/login", async (LoginRequest request, RuneDbContext db, IPasswordHasher<Player> hasher) =>
        {
            if (string.IsNullOrWhiteSpace(request.Identifier) || string.IsNullOrWhiteSpace(request.Password))
                return ApiError("validation_error", "Username/email and password are required.", 400);
            var identifier = request.Identifier.Trim().ToLowerInvariant();
            if (LoginGuard.IsLocked(identifier, out var wait))
                return ApiError("locked", $"Too many wrong passwords. Try again in {Math.Max(1, (int)Math.Ceiling(wait.TotalMinutes))} minutes.", 429);
            var player = await db.Players.FirstOrDefaultAsync(x => x.Email == identifier || x.Username.ToLower() == identifier);
            // One message for both cases, so the login form does not reveal which accounts exist.
            if (player is null || hasher.VerifyHashedPassword(player, player.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
            {
                LoginGuard.Failed(identifier);
                return ApiError("wrong_login", "That username/email and password do not match.", 401);
            }
            LoginGuard.Succeeded(identifier);
            if (player.Banned) return ApiError("banned", "This account has been banned.", 403);
            player.LastSeenAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Results.Ok(new { token = Sessions.CreateToken(player), needsClass = player.ClassName is null });
        }).RequireRateLimiting("login");

        // Swaps a valid login for a fresh one, so a player who keeps playing never gets signed out.
        app.MapPost("/api/v1/auth/refresh", async (ClaimsPrincipal user, RuneDbContext db) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            return Results.Ok(new { token = Sessions.CreateToken(player) });
        }).RequireAuthorization();

        app.MapGet("/api/v1/me", async (ClaimsPrincipal user, RuneDbContext db, GameRules r, ServerSettings server) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            await RealmEndpoints.EnsureRealm(db, player, server);
            // Opening the game counts as being seen. Saved at most every few minutes.
            if (player.LastSeenAtUtc is null || DateTime.UtcNow - player.LastSeenAtUtc > TimeSpan.FromMinutes(5))
            {
                player.LastSeenAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync();
            }
            return Results.Ok(PlayerDto(player, r));
        }).RequireAuthorization();

        app.MapPut("/api/v1/me/class", async (ChooseClassRequest request, ClaimsPrincipal user, RuneDbContext db, GameRules r) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            if (player.ClassName is not null) return ApiError("class_locked", "Class selection is already complete.", 409);
            if (r.Classes.All(x => x.Name != request.ClassName)) return ApiError("invalid_class", "Choose one of the listed classes.", 400);
            player.ClassName = request.ClassName;
            await db.SaveChangesAsync();
            return Results.Ok(PlayerDto(player, r));
        }).RequireAuthorization();

        app.MapGet("/api/v1/league", async (RuneDbContext db, GameRules r) =>
        {
            // Banned players are hidden from the board, as they can never be crowned.
            var players = await db.Players.Where(x => !x.Banned).OrderBy(x => x.League).ThenByDescending(x => x.Points).ThenBy(x => x.Username).Take(100).ToListAsync();
            var hall = await db.HallOfFame.OrderByDescending(x => x.CrownedAtUtc).ToListAsync();
            // The champion's class and picture as they are now, so the Hall shows a face, not just a name.
            var names = hall.Select(x => x.Username).Distinct().ToList();
            var crowned = await db.Players.Where(x => names.Contains(x.Username)).ToDictionaryAsync(x => x.Username);
            return Results.Ok(new
            {
                leagues = r.Leagues,
                minimumChampionMatches = r.MinimumChampionMatches,
                leaderboard = players.Select(x => new { x.Username, x.ClassName, x.League, leagueName = r.Leagues.First(l => l.Number == x.League).Name, x.Points, x.SeasonMatches, x.SeasonWins, avatarUrl = ProfileEndpoints.AvatarUrl(x) }),
                hallOfFame = hall.Select(x => new
                {
                    x.Id, x.Username, x.SeasonName, x.League, leagueName = r.Leagues.FirstOrDefault(l => l.Number == x.League)?.Name, x.Matches, x.CrownedAtUtc,
                    className = crowned.GetValueOrDefault(x.Username)?.ClassName, avatarUrl = crowned.TryGetValue(x.Username, out var p) ? ProfileEndpoints.AvatarUrl(p) : null
                })
            });
        });    }
}
