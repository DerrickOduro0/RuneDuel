using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

// Friend challenge codes: open one, wait for it to be taken, join a friend's.
public static class ChallengeEndpoints
{
    public static void MapChallengeEndpoints(this WebApplication app)
    {
        // The host creates a code and shares it. Whoever enters it first starts a duel with the host straight away.
        app.MapPost("/api/v1/challenges", async (ClaimsPrincipal user, RuneDbContext db, ServerSettings server) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null || player.ClassName is null) return ApiError("class_required", "Choose a class before you challenge anyone.", 400);
            if (await ActiveMatch(db, player.Id, server) is not null)
                return ApiError("match_in_progress", "You still have a duel in progress. Continue it or forfeit it first.", 409);
            var open = await OpenChallenge(db, player.Id);
            if (open is null)
            {
                string code;
                do code = ChallengeCode(); while (await db.FriendChallenges.AnyAsync(x => x.Code == code));
                open = new FriendChallenge { Id = Guid.NewGuid(), Code = code, HostId = player.Id, ExpiresAtUtc = DateTime.UtcNow.AddMinutes(server.ChallengeMinutes) };
                db.FriendChallenges.Add(open);
                await db.SaveChangesAsync();
            }
            return Results.Ok(ChallengeDto(open));
        }).RequireAuthorization();

        app.MapGet("/api/v1/challenges/mine", async (ClaimsPrincipal user, RuneDbContext db) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            // A challenge someone has just accepted is reported once so the host can enter the duel.
            var accepted = await db.FriendChallenges
                .Where(x => x.HostId == player.Id && x.CombatMatchId != null)
                .OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync();
            if (accepted is not null)
            {
                var match = await db.CombatMatches.FindAsync(accepted.CombatMatchId!.Value);
                db.FriendChallenges.Remove(accepted);
                await db.SaveChangesAsync();
                if (match is not null && match.CompletedAtUtc is null)
                    return Results.Ok(new { status = "accepted", matchId = (Guid?)match.Id, code = accepted.Code, expiresInSeconds = 0 });
            }
            var open = await OpenChallenge(db, player.Id);
            if (open is null) return Results.Ok(new { status = "none", matchId = (Guid?)null, code = (string?)null, expiresInSeconds = 0 });
            var invitee = open.InviteeId is Guid inviteeId ? (await db.Players.FindAsync(inviteeId))?.Username : null;
            return Results.Ok(ChallengeDto(open, invitee));
        }).RequireAuthorization();

        app.MapDelete("/api/v1/challenges/mine", async (ClaimsPrincipal user, RuneDbContext db) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is not null)
                await db.FriendChallenges.Where(x => x.HostId == player.Id && x.CombatMatchId == null).ExecuteDeleteAsync();
            return Results.NoContent();
        }).RequireAuthorization();

        app.MapPost("/api/v1/challenges/join", async (JoinChallengeRequest request, ClaimsPrincipal user, RuneDbContext db, ServerSettings server, GameEvents events) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null || player.ClassName is null) return ApiError("class_required", "Choose a class before you duel.", 400);
            var code = (request.Code ?? "").Trim().ToUpperInvariant();
            var challenge = await db.FriendChallenges.FirstOrDefaultAsync(x => x.Code == code && x.CombatMatchId == null);
            if (challenge is null || challenge.ExpiresAtUtc < DateTime.UtcNow)
                return ApiError("unknown_code", "That code is not open. Ask your friend for a new one.", 404);
            if (challenge.HostId == player.Id)
                return ApiError("own_code", "That is your own code. Send it to a friend.", 400);
            if (await ActiveMatch(db, player.Id, server) is not null)
                return ApiError("match_in_progress", "You still have a duel in progress. Continue it or forfeit it first.", 409);
            var host = await db.Players.FindAsync(challenge.HostId);
            if (host is null || host.ClassName is null)
                return ApiError("unknown_code", "That code is not open. Ask your friend for a new one.", 404);
            if (await ActiveMatch(db, host.Id, server) is not null)
                return ApiError("host_busy", $"{host.Username} is in another duel right now. Try again when it ends.", 409);

            var match = await StartDuelNow(db, host, player, DuelMode.Friend);
            challenge.CombatMatchId = match.Id;
            // Neither player should stay in a queue or keep another open code.
            await db.SaveChangesAsync();
            await db.MatchQueue.Where(x => (x.PlayerId == host.Id || x.PlayerId == player.Id) && !x.Matched).ExecuteDeleteAsync();
            await db.FriendChallenges.Where(x => x.HostId == player.Id && x.CombatMatchId == null).ExecuteDeleteAsync();
            // The host is waiting on their code; this takes them into the duel without waiting for their next check.
            await events.Challenge(match.Id, host.Id);
            return Results.Ok(new { matchId = match.Id, opponent = host.Username });
        }).RequireAuthorization();
    }
}
