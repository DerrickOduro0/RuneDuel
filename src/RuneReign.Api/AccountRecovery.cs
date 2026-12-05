using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

public sealed record ForgotPasswordRequest(string? Identifier);
public sealed record ResetPasswordRequest(string? Token, string? Password);
// Password accounts confirm with their password; Google accounts with no password type DELETE.
public sealed record DeleteAccountRequest(string? Password, string? Confirm);

// Forgot password (a one-hour link sent by email) and deleting your own account.
public static class AccountRecovery
{
    public static readonly TimeSpan ResetLifetime = TimeSpan.FromHours(1);
    // At most one reset email per account in this time, so the form cannot be used to flood someone's inbox.
    public static readonly TimeSpan ResetResendGap = TimeSpan.FromMinutes(2);

    public static void MapAccountRecovery(this WebApplication app)
    {
        // Always answers the same way, so the form does not reveal which accounts exist.
        app.MapPost("/api/v1/auth/forgot", async (ForgotPasswordRequest request, RuneDbContext db, IMailer mailer, IConfiguration config, IWebHostEnvironment env, ILogger<ForgotPasswordRequest> log) =>
        {
            var identifier = (request.Identifier ?? "").Trim().ToLowerInvariant();
            if (identifier.Length == 0) return ApiError("validation_error", "Enter your username or email.", 400);
            var done = Results.Ok(new { sent = true, message = "If that account exists, a reset link is on its way to its email. It works for one hour." });
            var player = await db.Players.FirstOrDefaultAsync(x => x.Email == identifier || x.Username.ToLower() == identifier);
            if (player is null || player.Banned) return done;
            if (player.ResetSentAtUtc is { } sent && DateTime.UtcNow - sent < ResetResendGap) return done;

            // The link must point at the real game, never at an address taken from the request (anyone could fake that).
            var site = (config["App:PublicUrl"] ?? (env.IsDevelopment() ? "http://localhost:3000" : "")).TrimEnd('/');
            if (site.Length == 0)
            {
                log.LogWarning("App:PublicUrl is not set, so a password reset link could not be made.");
                return done;
            }
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            player.ResetTokenHash = Hash(token);
            player.ResetExpiresAtUtc = DateTime.UtcNow + ResetLifetime;
            player.ResetSentAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();

            var link = $"{site}/?reset={token}";
            var name = WebUtility.HtmlEncode(player.Username);
            await mailer.Send(player.Email, "Reset your Rune Duel password",
                $"Hi {player.Username},\n\nSomeone (hopefully you) asked to reset the password for your Rune Duel account.\n\nChoose a new password here (the link works for one hour):\n{link}\n\nIf you did not ask for this, ignore this email. Your password stays the same.",
                $"<p>Hi {name},</p><p>Someone (hopefully you) asked to reset the password for your Rune Duel account.</p>" +
                $"<p><a href=\"{link}\" style=\"display:inline-block;padding:12px 22px;border-radius:8px;background:#5b7cfa;color:#fff;text-decoration:none;font-weight:700\">Choose a new password</a></p>" +
                "<p>The link works for one hour. If you did not ask for this, ignore this email. Your password stays the same.</p>");
            return done;
        }).RequireRateLimiting("register");

        app.MapPost("/api/v1/auth/reset", async (ResetPasswordRequest request, RuneDbContext db, IPasswordHasher<Player> hasher) =>
        {
            var token = (request.Token ?? "").Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(request.Password) || request.Password.Length < 8)
                return ApiError("too_short", "The new password needs at least 8 characters.", 400);
            var hash = token.Length == 64 ? Hash(token) : "";
            var player = hash.Length == 0 ? null : await db.Players.FirstOrDefaultAsync(x => x.ResetTokenHash == hash);
            if (player is null || player.Banned || player.ResetExpiresAtUtc is null || player.ResetExpiresAtUtc < DateTime.UtcNow)
                return ApiError("bad_link", "This reset link has expired or was already used. Ask for a new one.", 400);
            player.PasswordHash = hasher.HashPassword(player, request.Password);
            player.ResetTokenHash = null;
            player.ResetExpiresAtUtc = null;
            // Anyone who knew the old password is signed out everywhere.
            Sessions.EndAll(player);
            player.LastSeenAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
            LoginGuard.Succeeded(player.Username.ToLowerInvariant());
            LoginGuard.Succeeded(player.Email);
            return Results.Ok(new { token = Sessions.CreateToken(player), needsClass = player.ClassName is null });
        }).RequireRateLimiting("login");

        // Deletes the player's own account after they type their password.
        app.MapDelete("/api/v1/me", async (HttpRequest http, ClaimsPrincipal user, RuneDbContext db, IPasswordHasher<Player> hasher) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            DeleteAccountRequest? body = null;
            try { body = await http.ReadFromJsonAsync<DeleteAccountRequest>(); } catch (System.Text.Json.JsonException) { }
            if (string.IsNullOrEmpty(player.PasswordHash))
            {
                if (!string.Equals(body?.Confirm?.Trim(), "DELETE", StringComparison.Ordinal))
                    return ApiError("confirm", "Type DELETE to confirm.", 400);
            }
            else if (hasher.VerifyHashedPassword(player, player.PasswordHash, body?.Password ?? "") == PasswordVerificationResult.Failed)
                return ApiError("wrong_password", "That password is not right.", 400);
            if (player.IsAdmin)
                return ApiError("admin", "Admin accounts cannot be deleted here. Ask another admin to remove your admin rights first.", 409);
            if (await db.CombatMatches.AnyAsync(x => (x.PlayerAId == player.Id || x.PlayerBId == player.Id) && x.CompletedAtUtc == null))
                return ApiError("in_duel", "Finish or give up your current duel first.", 409);
            await Erase(db, player, hasher);
            return Results.Ok(new { deleted = true });
        }).RequireRateLimiting("login");
    }

    // Removes everything that identifies the player. The row itself stays (renamed, locked and hidden) so the
    // duels other players fought against them still add up; nothing in it points back to the person.
    public static async Task Erase(RuneDbContext db, Player player, IPasswordHasher<Player> hasher)
    {
        var oldName = player.Username;
        string newName;
        do newName = "Gone_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
        while (await db.Players.AnyAsync(x => x.Username == newName));

        await ProfileEndpoints.RemoveAvatar(db, player);
        player.Username = newName;
        player.Email = $"{player.Id:N}@deleted.invalid";
        player.PasswordHash = hasher.HashPassword(player, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        player.Motto = "";
        player.ResetTokenHash = null;
        player.ResetExpiresAtUtc = null;
        player.GoogleSub = null;
        player.Banned = true;
        player.DeletedAtUtc = DateTime.UtcNow;
        Sessions.EndAll(player);

        db.Friendships.RemoveRange(db.Friendships.Where(x => x.RequesterId == player.Id || x.AddresseeId == player.Id));
        db.FriendChallenges.RemoveRange(db.FriendChallenges.Where(x => (x.HostId == player.Id || x.InviteeId == player.Id) && x.CombatMatchId == null));
        db.MatchQueue.RemoveRange(db.MatchQueue.Where(x => x.PlayerId == player.Id));
        db.PushSubscriptions.RemoveRange(db.PushSubscriptions.Where(x => x.PlayerId == player.Id));
        db.PlayerMessages.RemoveRange(db.PlayerMessages.Where(x => x.PlayerId == player.Id));
        db.PlayerReports.RemoveRange(db.PlayerReports.Where(x => x.ReporterId == player.Id));
        foreach (var crown in await db.HallOfFame.Where(x => x.Username == oldName).ToListAsync()) crown.Username = newName;
        await db.SaveChangesAsync();
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}
