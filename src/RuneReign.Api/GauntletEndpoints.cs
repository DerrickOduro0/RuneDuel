using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

// The Shade Gauntlet: a PvE ladder of Shade duels for when the queue is empty. The floors themselves
// (difficulty, modifiers, rewards, healing between floors) are in RuneReign.Domain.Gauntlet.
// Gauntlet duels are Shade duels with Mode = "gauntlet", so they share every practice rule: no league points,
// no rating, no turn timer. They are settled from Duels.ApplyResult through Settle below.
public static class GauntletEndpoints
{
    public static void MapGauntletEndpoints(this WebApplication app)
    {
        app.MapGet("/api/v1/gauntlet", async (ClaimsPrincipal user, RuneDbContext db, ServerSettings server) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            return Results.Ok(await StateDto(db, player.Id, server));
        }).RequireAuthorization();

        // Starts a fresh run at floor 1 with full HP, and its first duel.
        app.MapPost("/api/v1/gauntlet/start", async (ClaimsPrincipal user, RuneDbContext db, GameRules rules, ServerSettings server) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null || player.ClassName is null) return ApiError("class_required", "Choose a class before you duel.", 400);
            if (await ActiveRun(db, player.Id) is not null)
                return ApiError("run_in_progress", "You already have a Gauntlet run. Continue it or abandon it first.", 409);
            if (await ActiveMatch(db, player.Id, server) is not null)
                return ApiError("match_in_progress", "You still have a duel in progress. Continue it or forfeit it first.", 409);
            var run = new GauntletRun { Id = Guid.NewGuid(), PlayerId = player.Id, Hp = Gauntlet.MaxHp };
            db.GauntletRuns.Add(run);
            var match = await StartFloor(db, rules, player, run);
            await db.SaveChangesAsync();
            return Results.Ok(new { matchId = match.Id, gauntlet = await StateDto(db, player.Id, server) });
        }).RequireAuthorization();

        // Fights the run's current floor: reopens the duel in progress, or starts the next one.
        app.MapPost("/api/v1/gauntlet/continue", async (ClaimsPrincipal user, RuneDbContext db, GameRules rules, ServerSettings server) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null || player.ClassName is null) return ApiError("class_required", "Choose a class before you duel.", 400);
            var run = await ActiveRun(db, player.Id);
            if (run is null) return ApiError("no_run", "You have no Gauntlet run. Start one first.", 404);
            var active = await ActiveMatch(db, player.Id, server);
            if (active is not null && active.Id == run.MatchId) return Results.Ok(new { matchId = active.Id, gauntlet = await StateDto(db, player.Id, server) });
            if (active is not null)
                return ApiError("match_in_progress", "You still have another duel in progress. Continue it or forfeit it first.", 409);
            var match = await StartFloor(db, rules, player, run);
            await db.SaveChangesAsync();
            return Results.Ok(new { matchId = match.Id, gauntlet = await StateDto(db, player.Id, server) });
        }).RequireAuthorization();

        // Ends the run where it stands. A floor duel in progress is forfeited. Rewards already paid are kept.
        app.MapPost("/api/v1/gauntlet/abandon", async (ClaimsPrincipal user, RuneDbContext db, GameRules rules, ServerSettings server) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            var run = await ActiveRun(db, player.Id);
            if (run is null) return ApiError("no_run", "You have no Gauntlet run to abandon.", 404);
            // Marked first, so the forfeit below does not settle the floor as an ordinary loss.
            run.Status = GauntletStatus.Abandoned;
            run.EndedAtUtc = DateTime.UtcNow;
            if (run.MatchId is Guid id)
            {
                // Read the duel under its lock, so a declaration landing at the same moment cannot be lost.
                using var held = await MatchLocks.Acquire(id);
                var match = await db.CombatMatches.FindAsync(id);
                if (match is not null && match.CompletedAtUtc is null)
                    await FinishByForfeit(db, match, player.Id, rules, server, $"{player.Username} left the Gauntlet.");
                await db.SaveChangesAsync();
            }
            else await db.SaveChangesAsync();
            return Results.Ok(await StateDto(db, player.Id, server));
        }).RequireAuthorization();
    }

    public static Task<GauntletRun?> ActiveRun(RuneDbContext db, Guid playerId) =>
        db.GauntletRuns.Where(x => x.PlayerId == playerId && x.Status == GauntletStatus.Active).OrderByDescending(x => x.StartedAtUtc).FirstOrDefaultAsync();

    // A Shade duel for the run's current floor, with that floor's modifiers and the HP the player carried in.
    private static async Task<CombatMatch> StartFloor(RuneDbContext db, GameRules rules, Player player, GauntletRun run)
    {
        // Leave the ranked queue if the player was still searching.
        await db.MatchQueue.Where(x => x.PlayerId == player.Id && !x.Matched).ExecuteDeleteAsync();
        var floor = Gauntlet.Floor(run.Floor);
        var classes = rules.Classes.Select(x => x.Name).ToList();
        var shadeClass = classes.Count > 0 ? classes[Random.Shared.Next(classes.Count)] : "Gravebound";
        var (_, gear) = await Equipment.Totals(db, player.Id);
        var now = DateTime.UtcNow;
        var match = new CombatMatch
        {
            Id = Guid.NewGuid(),
            PlayerAId = player.Id,
            PlayerBId = ShadeOpponent.Id,
            ClassA = player.ClassName!,
            ClassB = shadeClass,
            BonusesA = Equipment.Encode(gear),
            BonusesB = Equipment.Encode(floor.ShadeGear ?? []),
            HpA = Gauntlet.StartHp(run.Hp, floor),
            HpB = Gauntlet.MaxHp,
            ShieldB = floor.ShadeShield,
            ManaA = Math.Min(CombatEngine.ManaCap, CombatEngine.StartMana + gear[Equipment.Focus]),
            ManaB = Math.Min(CombatEngine.ManaCap, CombatEngine.StartMana + floor.ShadeMana),
            AcceptedA = true,
            AcceptedB = true,
            LastSeenA = now,
            LastSeenB = now,
            ShadeDifficulty = floor.Difficulty,
            Mode = DuelMode.Gauntlet,
            LastLog = $"Floor {floor.Number}: {floor.Name}. {floor.Modifier}"
        }.WithTalismans(await EquippedTalisman(db, player.Id, DuelMode.Gauntlet), null);
        RollTurnDice(match);
        db.CombatMatches.Add(match);
        run.MatchId = match.Id;
        run.MatchFloor = floor.Number;
        return match;
    }

    // Called once when a gauntlet duel ends. A win pays the floor's rewards, heals, and opens the next floor
    // (or wins the run on the last one). A loss or a draw ends the run.
    public static async Task Settle(RuneDbContext db, CombatMatch match, Guid? winnerId)
    {
        var run = await db.GauntletRuns.FirstOrDefaultAsync(x => x.MatchId == match.Id);
        // Abandoning marks the run before it forfeits the duel, so check the tracked status, not just the database's.
        if (run is null || run.Status != GauntletStatus.Active || run.MatchFloor != run.Floor) return;
        var floor = Gauntlet.Floor(run.Floor);
        if (winnerId != match.PlayerAId)
        {
            run.Status = GauntletStatus.Lost;
            run.EndedAtUtc = DateTime.UtcNow;
            return;
        }

        var drops = Materials.Parse(floor.RewardMaterials);
        var player = await db.Players.FindAsync(match.PlayerAId);
        if (player is not null) player.Coins += floor.RewardCoins;
        await Materials.Give(db, match.PlayerAId, drops);
        // Shown on the duel's result screen alongside any XP drops.
        match.CoinsA += floor.RewardCoins;
        match.DropsA = Materials.Format(Materials.Parse($"{match.DropsA},{floor.RewardMaterials}"));
        run.CoinsEarned += floor.RewardCoins;
        run.MaterialsEarned = Materials.Format(Materials.Parse($"{run.MaterialsEarned},{floor.RewardMaterials}"));
        run.FloorsCleared = floor.Number;
        if (floor.Number >= Gauntlet.FloorCount)
        {
            run.Status = GauntletStatus.Won;
            run.EndedAtUtc = DateTime.UtcNow;
        }
        else
        {
            run.Floor = floor.Number + 1;
            run.Hp = Gauntlet.HpAfterWin(match.HpA);
        }
    }

    public static async Task<string> OpponentName(RuneDbContext db, CombatMatch match)
    {
        var floor = await db.GauntletRuns.AsNoTracking().Where(x => x.MatchId == match.Id).Select(x => (int?)x.MatchFloor).FirstOrDefaultAsync();
        return floor is int n ? $"The Shade · Floor {n}" : "The Gauntlet Shade";
    }

    private static object FloorDto(GauntletFloor f) => new
    {
        number = f.Number, name = f.Name, difficulty = f.Difficulty, modifier = f.Modifier,
        playerHpPenalty = f.PlayerHpPenalty, shadeShield = f.ShadeShield, shadeMana = f.ShadeMana,
        rewardCoins = f.RewardCoins, rewards = Materials.DescribeCached(Materials.Parse(f.RewardMaterials))
    };

    private static object RunDto(GauntletRun r, CombatMatch? match) => new
    {
        id = r.Id, status = r.Status, floor = r.Floor, floorsCleared = r.FloorsCleared, hp = r.Hp,
        // The HP the next floor will actually start with, after its penalty.
        startHp = Gauntlet.StartHp(r.Hp, Gauntlet.Floor(r.Floor)),
        matchId = match is { CompletedAtUtc: null } ? match.Id : (Guid?)null,
        inDuel = match is { CompletedAtUtc: null },
        coinsEarned = r.CoinsEarned,
        materialsEarned = Materials.DescribeCached(Materials.Parse(r.MaterialsEarned)),
        startedAtUtc = r.StartedAtUtc, endedAtUtc = r.EndedAtUtc
    };

    public static async Task<object> StateDto(RuneDbContext db, Guid playerId, ServerSettings server)
    {
        var runs = db.GauntletRuns.Where(x => x.PlayerId == playerId);
        var active = await ActiveRun(db, playerId);
        var last = active is null
            ? await runs.Where(x => x.Status != GauntletStatus.Active).OrderByDescending(x => x.StartedAtUtc).FirstOrDefaultAsync()
            : null;
        var current = active ?? last;
        var match = current?.MatchId is Guid id ? await db.CombatMatches.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) : null;
        return new
        {
            floors = Gauntlet.Floors.Select(FloorDto),
            maxHp = Gauntlet.MaxHp,
            healBetweenFloors = Gauntlet.HealBetweenFloors,
            bestFloor = await runs.Select(x => (int?)x.FloorsCleared).MaxAsync() ?? 0,
            runsWon = await runs.CountAsync(x => x.Status == GauntletStatus.Won),
            run = active is null ? null : RunDto(active, match),
            lastRun = last is null ? null : RunDto(last, null)
        };
    }
}
