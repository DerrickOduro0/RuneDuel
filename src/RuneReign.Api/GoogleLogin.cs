using System.Text;
using System.Text.RegularExpressions;
using Google.Apis.Auth;
using Microsoft.EntityFrameworkCore;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

public sealed record GoogleLoginRequest(string? Credential, string? Username);
public sealed record GoogleIdentity(string Subject, string Email, bool EmailVerified, string? Name);

// Checks the sign-in token the "Sign in with Google" button hands the browser.
public interface IGoogleTokenValidator
{
    string? ClientId { get; }
    Task<GoogleIdentity?> Validate(string credential);
}

// Uses Google's own library: it checks Google's signature, that the token was made for this game (the client id) and is not expired.
public sealed class GoogleTokenValidator(IConfiguration config, ILogger<GoogleTokenValidator> log) : IGoogleTokenValidator
{
    public string? ClientId { get; } = string.IsNullOrWhiteSpace(config["Google:ClientId"]) ? null : config["Google:ClientId"]!.Trim();

    public async Task<GoogleIdentity?> Validate(string credential)
    {
        if (ClientId is null) return null;
        try
        {
            var payload = await GoogleJsonWebSignature.ValidateAsync(credential, new GoogleJsonWebSignature.ValidationSettings { Audience = [ClientId] });
            return new GoogleIdentity(payload.Subject, payload.Email ?? "", payload.EmailVerified, payload.Name ?? payload.GivenName);
        }
        catch (InvalidJwtException error)
        {
            log.LogInformation("Refused a Google sign-in: {Reason}", error.Message);
            return null;
        }
    }
}

// "Sign in with Google": signs in the account linked to that Google account, links an existing account with the same
// (Google-verified) email, or makes a new account once the player has picked a username.
public static class GoogleLogin
{
    public static void MapGoogleLogin(this WebApplication app)
    {
        // Tells the login screen whether to show the Google button, and which client id to use.
        app.MapGet("/api/v1/auth/options", (IGoogleTokenValidator google) => Results.Ok(new { googleClientId = google.ClientId }));

        app.MapPost("/api/v1/auth/google", async (GoogleLoginRequest request, RuneDbContext db, IGoogleTokenValidator google, IConfiguration config) =>
        {
            if (google.ClientId is null) return ApiError("google_off", "Google sign-in is not set up on this server.", 404);
            if (string.IsNullOrWhiteSpace(request.Credential)) return ApiError("validation_error", "Google did not send a sign-in.", 400);
            var who = await google.Validate(request.Credential);
            if (who is null) return ApiError("google_refused", "Google sign-in did not work. Try again.", 401);
            var email = who.Email.Trim().ToLowerInvariant();

            var player = await db.Players.FirstOrDefaultAsync(x => x.GoogleSub == who.Subject);
            // An account that already uses this email. Only joined when Google has confirmed the email belongs to this person.
            if (player is null && who.EmailVerified && email.Length > 0)
            {
                player = await db.Players.FirstOrDefaultAsync(x => x.Email == email && x.DeletedAtUtc == null);
                if (player is not null && player.GoogleSub is null)
                {
                    player.GoogleSub = who.Subject;
                    // Anyone else signed in to this account (say, someone who signed up with this email first) is signed out.
                    Sessions.EndAll(player);
                }
            }
            if (player is not null)
            {
                if (player.Banned) return ApiError("banned", "This account has been banned.", 403);
                player.LastSeenAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync();
                return Results.Ok(new { token = Sessions.CreateToken(player), needsClass = player.ClassName is null });
            }

            // A new player. First visit: suggest a username. Second: make the account with the name they chose.
            if (email.Length == 0 || await db.Players.AnyAsync(x => x.Email == email))
                return ApiError("email_taken", "An account already uses this email. Log in with your password, then you can use Google next time.", 409);
            if (string.IsNullOrWhiteSpace(request.Username))
                return Results.Ok(new { needsUsername = true, suggestion = await Suggest(db, who), email });
            var name = request.Username.Trim();
            if (name.Length is < 3 or > 20 || !Regex.IsMatch(name, "^[A-Za-z0-9_]+$"))
                return ApiError("validation_error", "Usernames are 3-20 letters, numbers or underscores.", 400);
            if (await Moderation.UsernameProblem(db, name) is { } problem) return ApiError("name_not_allowed", problem, 400);
            var lower = name.ToLowerInvariant();
            if (await db.Players.AnyAsync(x => x.Username.ToLower() == lower)) return ApiError("account_exists", "That username is taken. Pick another.", 409);

            player = new Player { Id = Guid.NewGuid(), Username = name, Email = email, PasswordHash = "", GoogleSub = who.Subject, CreatedAtUtc = DateTime.UtcNow, LastSeenAtUtc = DateTime.UtcNow };
            player.IsAdmin = (config["Admin:Users"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(x => string.Equals(x, player.Username, StringComparison.OrdinalIgnoreCase));
            db.Players.Add(player);
            await db.SaveChangesAsync();
            return Results.Ok(new { token = Sessions.CreateToken(player), needsClass = true });
        }).RequireRateLimiting("register");
    }

    // A free, allowed username made from the Google name (or the start of the email).
    private static async Task<string> Suggest(RuneDbContext db, GoogleIdentity who)
    {
        var source = !string.IsNullOrWhiteSpace(who.Name) ? who.Name! : who.Email.Split('@')[0];
        var sb = new StringBuilder();
        foreach (var ch in source.Normalize(NormalizationForm.FormD))
        {
            if (ch is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9') sb.Append(ch);
            else if ((ch == ' ' || ch == '_' || ch == '.' || ch == '-') && sb.Length > 0 && sb[^1] != '_') sb.Append('_');
        }
        var baseName = sb.ToString().Trim('_');
        if (baseName.Length > 16) baseName = baseName[..16].Trim('_');
        if (baseName.Length < 3 || await Moderation.UsernameProblem(db, baseName) is not null) baseName = "Mage";
        for (var i = 0; i < 20; i++)
        {
            var candidate = i == 0 && baseName != "Mage" ? baseName : $"{baseName}{Random.Shared.Next(10, 9999)}";
            var lower = candidate.ToLowerInvariant();
            if (!await db.Players.AnyAsync(x => x.Username.ToLower() == lower)) return candidate;
        }
        return "";
    }
}
