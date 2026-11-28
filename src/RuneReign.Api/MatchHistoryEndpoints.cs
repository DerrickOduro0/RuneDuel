using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

// A player's finished duels and the round-by-round record of one.
public static class MatchHistoryEndpoints
{
    public static void MapMatchHistoryEndpoints(this WebApplication app)
    {
        // Replays and stats live in their own file but belong with history.
        app.MapMatchReplayEndpoints();

        // Match history: the player's finished duels, newest first.
        app.MapGet("/api/v1/matches", async (ClaimsPrincipal user, RuneDbContext db, int? take) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            var limit = Math.Clamp(take ?? 20, 1, 50);
            var matches = await db.CombatMatches.AsNoTracking()
                .Where(x => (x.PlayerAId == player.Id || x.PlayerBId == player.Id) && x.CompletedAtUtc != null)
                .OrderByDescending(x => x.CompletedAtUtc)
                .Take(limit)
                .ToListAsync();
            var opponentIds = matches.Select(x => x.PlayerAId == player.Id ? x.PlayerBId : x.PlayerAId).Distinct().ToList();
            var names = await db.Players.AsNoTracking().Where(x => opponentIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Username);
            return Results.Ok(matches.Select(x => HistoryEntry(x, player.Id, names)));
        }).RequireAuthorization();

        app.MapGet("/api/v1/matches/{matchId:guid}", async (Guid matchId, ClaimsPrincipal user, RuneDbContext db) =>
        {
            var player = await CurrentPlayer(user, db);
            var match = await db.CombatMatches.AsNoTracking().FirstOrDefaultAsync(x => x.Id == matchId);
            if (player is null || match is null || (match.PlayerAId != player.Id && match.PlayerBId != player.Id) || match.CompletedAtUtc is null)
                return ApiError("not_found", "Match not found.", 404);
            var isA = match.PlayerAId == player.Id;
            var names = await db.Players.AsNoTracking().Where(x => x.Id == match.PlayerAId || x.Id == match.PlayerBId).ToDictionaryAsync(x => x.Id, x => x.Username);
            var rounds = await db.CombatRounds.AsNoTracking().Where(x => x.MatchId == matchId).OrderBy(x => x.Turn).ToListAsync();
            return Results.Ok(new
            {
                match = HistoryEntry(match, player.Id, names),
                rounds = rounds.Select(r =>
                {
                    var mine = isA ? (r.RuneA, r.FormA, r.StateA, r.HpA) : (r.RuneB, r.FormB, r.StateB, r.HpB);
                    var theirs = isA ? (r.RuneB, r.FormB, r.StateB, r.HpB) : (r.RuneA, r.FormA, r.StateA, r.HpA);
                    var clash = mine.Item3 == theirs.Item3 ? "even" : ShadeBot.Counter(theirs.Item3) == mine.Item3 ? "won" : "lost";
                    return new
                    {
                        r.Turn,
                        me = new { rune = mine.Item1, symbol = CombatEngine.GetRuneSymbol(mine.Item1), form = mine.Item2, state = mine.Item3, committed = CombatEngine.GetFormState(mine.Item2) == mine.Item3 },
                        them = new { rune = theirs.Item1, symbol = CombatEngine.GetRuneSymbol(theirs.Item1), form = theirs.Item2, state = theirs.Item3, committed = CombatEngine.GetFormState(theirs.Item2) == theirs.Item3 },
                        clash,
                        myHp = mine.Item4,
                        opponentHp = theirs.Item4
                    };
                })
            });
        }).RequireAuthorization();
    }
}
