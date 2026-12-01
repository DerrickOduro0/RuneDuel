using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

public sealed record AdminTowerFloorEdit(
    string? Name, string? Difficulty, string? Modifier, int? ShadeShield, int? ShadeMana, int[]? ShadeGear,
    int? PlayerHpPenalty, int? RewardCoins, int? RewardGems, string? RewardMaterials);

// The Tower: up to 100 floors of Shade duels with saved progress. The floors are rows in TowerFloors (built on the
// admin page); what each player has cleared is in TowerClears. Floor duels are Shade duels with Mode = "tower", so they
// share every practice rule (no league points, rating or turn timer) and are settled from Duels.ApplyResult through Settle.
public static class TowerEndpoints
{
    public static void MapTowerEndpoints(this WebApplication app)
    {
        app.MapGet("/api/v1/tower", async (ClaimsPrincipal user, RuneDbContext db, ServerSettings server) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            await CarryOverGauntlet(db, player.Id);
            return Results.Ok(await StateDto(db, player.Id, server));
        }).RequireAuthorization();

        // Fights floor {number}: reopens that floor's duel if it is still going, or starts a new one.
        app.MapPost("/api/v1/tower/floors/{number:int}/start", async (int number, ClaimsPrincipal user, RuneDbContext db, GameRules rules, ServerSettings server) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null || player.ClassName is null) return ApiError("class_required", "Choose a class before you duel.", 400);
            var floor = await db.TowerFloors.AsNoTracking().FirstOrDefaultAsync(x => x.Number == number);
            if (floor is null) return ApiError("coming_soon", "This floor of the Tower has not been built yet.", 404);
            await CarryOverGauntlet(db, player.Id);
            if (!Tower.IsUnlocked(number, await HighestCleared(db, player.Id)))
                return ApiError("floor_locked", "Clear the floor below first.", 403);
            var active = await ActiveMatch(db, player.Id, server);
            if (active is not null)
            {
                var activeFloor = await db.TowerDuels.AsNoTracking().Where(x => x.MatchId == active.Id).Select(x => (int?)x.Floor).FirstOrDefaultAsync();
                if (activeFloor == number) return Results.Ok(new { matchId = active.Id, tower = await StateDto(db, player.Id, server) });
                return ApiError("match_in_progress", "You still have a duel in progress. Continue it or forfeit it first.", 409);
            }
            var match = await StartFloor(db, rules, player, floor);
            await db.SaveChangesAsync();
            return Results.Ok(new { matchId = match.Id, tower = await StateDto(db, player.Id, server) });
        }).RequireAuthorization();
    }

    public static async Task<int> HighestCleared(RuneDbContext db, Guid playerId) =>
        await db.TowerClears.Where(x => x.PlayerId == playerId).Select(x => (int?)x.Floor).MaxAsync() ?? 0;

    // A Shade duel for one floor, with that floor's Shade, rules and the player's own gear and talisman.
    private static async Task<CombatMatch> StartFloor(RuneDbContext db, GameRules rules, Player player, TowerFloor floor)
    {
        // Leave the ranked queue if the player was still searching.
        await db.MatchQueue.Where(x => x.PlayerId == player.Id && !x.Matched).ExecuteDeleteAsync();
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
            BonusesB = Equipment.Encode(Equipment.Decode(floor.ShadeGear)),
            HpA = Tower.StartHp(floor.PlayerHpPenalty),
            HpB = Tower.MaxHp,
            ShieldB = floor.ShadeShield,
            ManaA = Math.Min(CombatEngine.ManaCap, CombatEngine.StartMana + gear[Equipment.Focus]),
            ManaB = Math.Min(CombatEngine.ManaCap, CombatEngine.StartMana + floor.ShadeMana),
            AcceptedA = true,
            AcceptedB = true,
            LastSeenA = now,
            LastSeenB = now,
            ShadeDifficulty = floor.Difficulty,
            Mode = DuelMode.Tower,
            LastLog = $"Floor {floor.Number}: {floor.Name}. {floor.Modifier}".Trim()
        }.WithTalismans(await EquippedTalisman(db, player.Id, DuelMode.Tower), null);
        RollTurnDice(match);
        db.CombatMatches.Add(match);
        db.TowerDuels.Add(new TowerDuel { MatchId = match.Id, PlayerId = player.Id, Floor = floor.Number, StartedAtUtc = now });
        return match;
    }

    // Called once when a Tower duel ends. A win marks the floor cleared; the first clear of a floor pays its rewards.
    // A loss or draw changes nothing: the player can try again whenever they like.
    public static async Task Settle(RuneDbContext db, CombatMatch match, Guid? winnerId)
    {
        var duel = await db.TowerDuels.FirstOrDefaultAsync(x => x.MatchId == match.Id);
        if (duel is null || duel.SettledAtUtc is not null) return;
        duel.SettledAtUtc = DateTime.UtcNow;
        duel.Won = winnerId == match.PlayerAId;
        if (!duel.Won) return;

        var clear = await db.TowerClears.FirstOrDefaultAsync(x => x.PlayerId == duel.PlayerId && x.Floor == duel.Floor);
        if (clear is not null) { clear.Wins++; return; }
        db.TowerClears.Add(new TowerClear { PlayerId = duel.PlayerId, Floor = duel.Floor, Wins = 1, FirstClearedAtUtc = DateTime.UtcNow });
        duel.FirstClear = true;
        var floor = await db.TowerFloors.AsNoTracking().FirstOrDefaultAsync(x => x.Number == duel.Floor);
        if (floor is null) return;
        var player = await db.Players.FindAsync(duel.PlayerId);
        if (player is not null) { player.Coins += floor.RewardCoins; player.Gems += floor.RewardGems; }
        await Materials.Give(db, duel.PlayerId, Materials.Parse(floor.RewardMaterials));
        // Shown on the duel's result screen alongside any XP drops.
        match.CoinsA += floor.RewardCoins;
        match.DropsA = Materials.Format(Materials.Parse($"{match.DropsA},{floor.RewardMaterials}"));
    }

    public static async Task<string> OpponentName(RuneDbContext db, CombatMatch match)
    {
        var floor = await db.TowerDuels.AsNoTracking().Where(x => x.MatchId == match.Id).Select(x => (int?)x.Floor).FirstOrDefaultAsync();
        return floor is int n ? $"The Shade · Floor {n}" : "The Tower Shade";
    }

    // Players who climbed the old Shade Gauntlet keep those floors: they count as cleared in the Tower,
    // without paying their rewards again. Runs once, the first time a player with no Tower progress opens it.
    private static async Task CarryOverGauntlet(RuneDbContext db, Guid playerId)
    {
        if (await db.TowerClears.AnyAsync(x => x.PlayerId == playerId)) return;
        var best = await db.GauntletRuns.Where(x => x.PlayerId == playerId).Select(x => (int?)x.FloorsCleared).MaxAsync() ?? 0;
        if (best <= 0) return;
        var built = await db.TowerFloors.Where(x => x.Number <= best).Select(x => x.Number).ToListAsync();
        for (var n = 1; n <= best && built.Contains(n); n++)
            db.TowerClears.Add(new TowerClear { PlayerId = playerId, Floor = n, CarriedOver = true });
        await db.SaveChangesAsync();
    }

    public static object FloorDto(TowerFloor f) => new
    {
        number = f.Number, name = f.Name, difficulty = f.Difficulty, modifier = f.Modifier,
        shadeShield = f.ShadeShield, shadeMana = f.ShadeMana, shadeGear = Equipment.StatsObject(Equipment.Decode(f.ShadeGear)),
        playerHpPenalty = f.PlayerHpPenalty, startHp = Tower.StartHp(f.PlayerHpPenalty),
        rewardCoins = f.RewardCoins, rewardGems = f.RewardGems, rewards = Materials.DescribeCached(Materials.Parse(f.RewardMaterials))
    };

    // All 100 floors in order. Each is "cleared", "open" (the next to beat), "locked" (built, but a floor below is not
    // cleared yet) or "soon" (not built yet).
    public static async Task<object> StateDto(RuneDbContext db, Guid playerId, ServerSettings server)
    {
        var floors = await db.TowerFloors.AsNoTracking().ToDictionaryAsync(x => x.Number);
        var clears = await db.TowerClears.AsNoTracking().Where(x => x.PlayerId == playerId).ToDictionaryAsync(x => x.Floor);
        var highest = clears.Count == 0 ? 0 : clears.Keys.Max();
        var active = await ActiveMatch(db, playerId, server);
        var activeFloor = active is null ? null
            : await db.TowerDuels.AsNoTracking().Where(x => x.MatchId == active.Id).Select(x => (int?)x.Floor).FirstOrDefaultAsync();
        var next = Enumerable.Range(1, Tower.MaxFloors).FirstOrDefault(n => !clears.ContainsKey(n), Tower.MaxFloors);
        return new
        {
            maxFloors = Tower.MaxFloors,
            maxHp = Tower.MaxHp,
            built = floors.Count,
            highestCleared = highest,
            cleared = clears.Count,
            nextFloor = next,
            nextBuilt = floors.ContainsKey(next),
            activeMatchId = activeFloor is null ? (Guid?)null : active!.Id,
            activeFloor,
            // Another duel (ranked, practice) blocks starting a floor.
            otherDuel = active is not null && activeFloor is null,
            floors = Enumerable.Range(1, Tower.MaxFloors).Select(n =>
            {
                var built = floors.TryGetValue(n, out var f);
                var clear = clears.GetValueOrDefault(n);
                var state = clear is not null ? "cleared" : !built ? "soon" : Tower.IsUnlocked(n, highest) ? "open" : "locked";
                return new
                {
                    number = n, state, built,
                    wins = clear?.Wins ?? 0,
                    firstClearedAtUtc = clear?.FirstClearedAtUtc,
                    floor = built ? FloorDto(f!) : null
                };
            })
        };
    }

    // ---- admin: the floor builder ----

    // Applies an edit to a floor, or returns the first problem with it.
    public static string? Apply(TowerFloor f, AdminTowerFloorEdit e, ISet<string> knownMaterials)
    {
        if (e.Name is not null)
        {
            var name = e.Name.Trim();
            if (name.Length is 0 or > 64) return "A floor needs a name of up to 64 characters.";
            f.Name = name;
        }
        if (e.Difficulty is not null)
        {
            if (!Tower.Difficulties.Contains(e.Difficulty)) return "The Shade must be easy, hard or master.";
            f.Difficulty = e.Difficulty;
        }
        if (e.Modifier is not null)
        {
            var text = e.Modifier.Trim();
            if (text.Length > 300) return "The floor's rule text is at most 300 characters.";
            f.Modifier = text;
        }
        if (e.ShadeShield is not null) { if (e.ShadeShield is < 0 or > 20) return "The Shade's starting ward must be 0 to 20."; f.ShadeShield = e.ShadeShield.Value; }
        if (e.ShadeMana is not null) { if (e.ShadeMana < 0 || e.ShadeMana > CombatEngine.ManaCap) return $"The Shade's extra mana must be 0 to {CombatEngine.ManaCap}."; f.ShadeMana = e.ShadeMana.Value; }
        if (e.ShadeGear is not null)
        {
            if (e.ShadeGear.Length > Equipment.Keys.Length || e.ShadeGear.Any(x => x is < 0 or > 5)) return "Each of the Shade's attribute points must be 0 to 5.";
            f.ShadeGear = Equipment.Encode(e.ShadeGear);
        }
        if (e.PlayerHpPenalty is not null)
        {
            var most = Tower.MaxHp - Tower.MinStartHp;
            if (e.PlayerHpPenalty < 0 || e.PlayerHpPenalty > most) return $"The HP penalty must be 0 to {most}.";
            f.PlayerHpPenalty = e.PlayerHpPenalty.Value;
        }
        if (e.RewardCoins is not null) { if (e.RewardCoins is < 0 or > 100000) return "Coins must be 0 to 100000."; f.RewardCoins = e.RewardCoins.Value; }
        if (e.RewardGems is not null) { if (e.RewardGems is < 0 or > 1000) return "Gems must be 0 to 1000."; f.RewardGems = e.RewardGems.Value; }
        if (e.RewardMaterials is not null)
        {
            var parsed = Materials.Parse(e.RewardMaterials);
            var unknown = parsed.Where(x => !knownMaterials.Contains(x.Key)).Select(x => x.Key).ToList();
            if (unknown.Count > 0) return $"Unknown material: {string.Join(", ", unknown)}.";
            f.RewardMaterials = Materials.Format(parsed);
        }
        if (string.IsNullOrWhiteSpace(f.Name)) return "A floor needs a name.";
        f.UpdatedAtUtc = DateTime.UtcNow;
        return null;
    }

    public static async Task<object> AdminDto(RuneDbContext db)
    {
        var floors = await db.TowerFloors.AsNoTracking().OrderBy(x => x.Number).ToListAsync();
        var clearedBy = await db.TowerClears.AsNoTracking().GroupBy(x => x.Floor).Select(g => new { floor = g.Key, count = g.Count() }).ToDictionaryAsync(x => x.floor, x => x.count);
        var tried = await db.TowerDuels.AsNoTracking().GroupBy(x => x.Floor)
            .Select(g => new { floor = g.Key, duels = g.Count(), wins = g.Count(x => x.Won) }).ToDictionaryAsync(x => x.floor);
        return new
        {
            maxFloors = Tower.MaxFloors,
            maxHp = Tower.MaxHp,
            maxPenalty = Tower.MaxHp - Tower.MinStartHp,
            manaCap = CombatEngine.ManaCap,
            difficulties = Tower.Difficulties,
            attributes = Equipment.Keys,
            materials = await db.Materials.AsNoTracking().OrderBy(x => x.SortOrder).Select(x => new { x.Key, x.Name, x.Icon, x.Rarity }).ToListAsync(),
            floors = floors.Select(f => new
            {
                f.Number, f.Name, f.Difficulty, f.Modifier, f.ShadeShield, f.ShadeMana,
                shadeGear = Equipment.Decode(f.ShadeGear), f.PlayerHpPenalty, f.RewardCoins, f.RewardGems, f.RewardMaterials, f.UpdatedAtUtc,
                clearedBy = clearedBy.GetValueOrDefault(f.Number),
                duels = tried.GetValueOrDefault(f.Number)?.duels ?? 0,
                wins = tried.GetValueOrDefault(f.Number)?.wins ?? 0
            })
        };
    }

    // The starting floors, copied in once (when the table is empty) so the Tower is playable straight away.
    public static void Seed(RuneDbContext db)
    {
        if (db.TowerFloors.Any()) return;
        foreach (var s in Tower.Seed)
            db.TowerFloors.Add(new TowerFloor
            {
                Number = s.Number, Name = s.Name, Difficulty = s.Difficulty, Modifier = s.Modifier,
                ShadeShield = s.ShadeShield, ShadeMana = s.ShadeMana, ShadeGear = Equipment.Encode(s.ShadeGear ?? []),
                PlayerHpPenalty = s.PlayerHpPenalty, RewardCoins = s.RewardCoins, RewardGems = s.RewardGems, RewardMaterials = s.RewardMaterials
            });
    }
}
