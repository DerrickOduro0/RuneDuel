using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

// The ranked, casual and Rune Trial queue: joining, polling, accepting a found match, leaving.
public static class MatchmakingEndpoints
{
    public static void MapMatchmakingEndpoints(this WebApplication app)
    {
        app.MapPost("/api/v1/matchmaking/queue", async (ClaimsPrincipal user, RuneDbContext db, GameRules r, ServerSettings server, GameEvents events, QueueRequest? request) =>
        {
            var mode = (request?.Mode ?? DuelMode.Ranked).ToLowerInvariant();
            if (!DuelMode.IsQueueMode(mode)) return ApiError("invalid_mode", "Choose ranked, casual, draft or trial.", 400);
            var player = await CurrentPlayer(user, db);
            if (player is null || player.ClassName is null) return ApiError("class_required", "Choose a class before matchmaking.", 400);
            if (await ActiveMatch(db, player.Id, server) is not null)
                return ApiError("match_in_progress", "You still have a duel in progress. Continue it or forfeit it first.", 409);
            await RemoveExpiredQueueEntries(db, r);
            var existing = await db.MatchQueue.FirstOrDefaultAsync(x => x.PlayerId == player.Id && !x.Matched);
            if (existing is not null)
            {
                existing.LastHeartbeatUtc = DateTime.UtcNow;
                // Switching modes starts the wait again.
                if (existing.Mode != mode) { existing.Mode = mode; existing.JoinedAtUtc = DateTime.UtcNow; }
                await db.SaveChangesAsync();
                await Found(events, await TryMatch(db, r, server));
                return Results.Ok(new { queued = true, status = "searching", mode });
            }

            var now = DateTime.UtcNow;
            var entry = new MatchQueueEntry { Id = Guid.NewGuid(), PlayerId = player.Id, JoinedAtUtc = now, LastHeartbeatUtc = now, Mode = mode };
            db.MatchQueue.Add(entry);
            await db.SaveChangesAsync();
            await Found(events, await TryMatch(db, r, server));
            return Results.Ok(new { queued = true, status = "searching", mode });
        }).RequireAuthorization();

        app.MapGet("/api/v1/matchmaking/status", async (ClaimsPrincipal user, RuneDbContext db, GameRules r, ServerSettings server, GameEvents events) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            await Expired(events, await ResolveExpiredPendingMatches(db, server));
            await RemoveExpiredQueueEntries(db, r);
            var entry = await db.MatchQueue.FirstOrDefaultAsync(x => x.PlayerId == player.Id && !x.Matched);
            if (entry is not null)
            {
                entry.LastHeartbeatUtc = DateTime.UtcNow;
                await db.SaveChangesAsync();
                await Found(events, await TryMatch(db, r, server));
            }

            var matched = await db.MatchQueue.FirstOrDefaultAsync(x => x.PlayerId == player.Id && x.Matched && x.CombatMatchId != null);
            if (matched?.CombatMatchId is Guid combatId)
            {
                var combat = await db.CombatMatches.FindAsync(combatId);
                if (combat is null || combat.CompletedAtUtc is not null)
                {
                    await db.MatchQueue.Where(x => x.CombatMatchId == combatId).ExecuteDeleteAsync();
                    return Results.Ok(new { status = "idle", matchId = (Guid?)null, opponent = (object?)null });
                }

                matched.LastHeartbeatUtc = DateTime.UtcNow;
                await db.SaveChangesAsync();
                var isA = combat.PlayerAId == player.Id;
                if (combat.AcceptDeadlineUtc is DateTime deadline)
                {
                    // Both players must press Enter Match before the countdown ends. The opponent stays hidden until then.
                    var secondsLeft = (int)Math.Ceiling(Math.Max(0, (deadline - DateTime.UtcNow).TotalSeconds));
                    return Results.Ok(new { status = "found", mode = combat.Mode, matchId = (Guid?)null, opponent = (object?)null, accepted = isA ? combat.AcceptedA : combat.AcceptedB, secondsLeft, acceptWindowSeconds = server.AcceptWindowSeconds });
                }

                var opponent = await db.Players.FindAsync(isA ? combat.PlayerBId : combat.PlayerAId);
                return Results.Ok(new { status = "ready", mode = combat.Mode, matchId = (Guid?)combat.Id, opponent = opponent is null ? null : new { opponent.Username, opponent.ClassName, opponent.League } });
            }
            // How many other players are searching the same mode, so the search screen can say when the realm is quiet.
            var othersSearching = entry is null ? 0 : await db.MatchQueue.CountAsync(x => !x.Matched && x.PlayerId != player.Id && x.Mode == entry.Mode);
            return Results.Ok(new { status = entry is null ? "idle" : "searching", mode = entry?.Mode, matchId = (Guid?)null, opponent = (object?)null, othersSearching });
        }).RequireAuthorization();

        app.MapPost("/api/v1/matchmaking/accept", async (ClaimsPrincipal user, RuneDbContext db, ServerSettings server, GameEvents events) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            await Expired(events, await ResolveExpiredPendingMatches(db, server));
            var entry = await db.MatchQueue.FirstOrDefaultAsync(x => x.PlayerId == player.Id && x.Matched && x.CombatMatchId != null);
            var combat = entry?.CombatMatchId is Guid combatId ? await db.CombatMatches.FindAsync(combatId) : null;
            // Both players often accept at the same moment; take turns and read the match again so neither acceptance is lost.
            using var matchLock = combat is null ? null : await MatchLocks.Acquire(combat.Id);
            if (combat is not null) await db.Entry(combat).ReloadAsync();
            if (combat is null || combat.AcceptDeadlineUtc is null)
                return ApiError("no_pending_match", "There is no match waiting for you to accept.", 409);
            if (combat.PlayerAId == player.Id) combat.AcceptedA = true; else combat.AcceptedB = true;
            if (combat.AcceptedA && combat.AcceptedB)
            {
                combat.AcceptDeadlineUtc = null;
                // Draft opens its ban phase here; other modes roll turn 1.
                Drafts.BeginDuel(combat);
                combat.CreatedAtUtc = DateTime.UtcNow;
            }
            await db.SaveChangesAsync();
            // The other player's Match Found screen shows who has entered, and both move on once the duel starts.
            await events.Matchmaking([combat.PlayerAId, combat.PlayerBId]);
            return Results.Ok(new { accepted = true, ready = combat.AcceptDeadlineUtc is null });
        }).RequireAuthorization();

        app.MapDelete("/api/v1/matchmaking/queue", async (ClaimsPrincipal user, RuneDbContext db, GameEvents events) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is not null)
            {
                var mine = await db.MatchQueue.Where(x => x.PlayerId == player.Id).ToListAsync();
                var startedIds = new List<Guid>();
                var sentBack = new List<Guid>();
                foreach (var entry in mine.Where(x => x.Matched && x.CombatMatchId != null))
                {
                    var combat = await db.CombatMatches.FindAsync(entry.CombatMatchId!.Value);
                    if (combat is not null && combat.AcceptDeadlineUtc is not null)
                    {
                        // Leaving a match that is still waiting for acceptance sends the other player back to searching.
                        var others = await db.MatchQueue.Where(x => x.CombatMatchId == combat.Id && x.PlayerId != player.Id).ToListAsync();
                        foreach (var other in others)
                        {
                            other.Matched = false; other.OpponentId = null; other.CombatMatchId = null;
                            other.LastHeartbeatUtc = DateTime.UtcNow;
                            sentBack.Add(other.PlayerId);
                        }
                        db.CombatMatches.Remove(combat);
                    }
                    else startedIds.Add(entry.CombatMatchId!.Value);
                }
                db.MatchQueue.RemoveRange(mine);
                await db.SaveChangesAsync();
                if (startedIds.Count > 0)
                    await db.MatchQueue.Where(x => x.CombatMatchId != null && startedIds.Contains(x.CombatMatchId.Value)).ExecuteDeleteAsync();
                await events.Matchmaking(sentBack);
            }
            return Results.NoContent();
        }).RequireAuthorization();
    }

    // Both players of a freshly found match see the Match Found screen straight away.
    private static Task Found(GameEvents events, CombatMatch? match) =>
        match is null ? Task.CompletedTask : events.Matchmaking([match.PlayerAId, match.PlayerBId]);

    // Players whose found match timed out go back to searching (or leave the queue).
    private static Task Expired(GameEvents events, List<Guid> players) =>
        players.Count == 0 ? Task.CompletedTask : events.Matchmaking(players);
}
