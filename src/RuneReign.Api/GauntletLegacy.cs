using Microsoft.EntityFrameworkCore;

namespace RuneReign.Api;

// The Shade Gauntlet was retired when the Tower replaced it (its eight floors are the Tower's first eight).
// Only what a Gauntlet duel still in progress needs is left: a name for the Shade, and settling the duel.
// Old runs stay in GauntletRuns; players' best runs carry over as cleared Tower floors (TowerEndpoints.CarryOverGauntlet).
public static class GauntletLegacy
{
    // A Gauntlet duel that finishes now ends its run. A win still pays the floor's rewards, read from the Tower floor
    // with the same number.
    public static async Task Settle(RuneDbContext db, CombatMatch match, Guid? winnerId)
    {
        var run = await db.GauntletRuns.FirstOrDefaultAsync(x => x.MatchId == match.Id);
        if (run is null || run.Status != GauntletStatus.Active || run.MatchFloor != run.Floor) return;
        run.EndedAtUtc = DateTime.UtcNow;
        if (winnerId != match.PlayerAId) { run.Status = GauntletStatus.Lost; return; }
        run.Status = GauntletStatus.Abandoned;
        run.FloorsCleared = run.Floor;
        var floor = await db.TowerFloors.AsNoTracking().FirstOrDefaultAsync(x => x.Number == run.Floor);
        if (floor is null) return;
        var player = await db.Players.FindAsync(match.PlayerAId);
        if (player is not null) player.Coins += floor.RewardCoins;
        await Materials.Give(db, match.PlayerAId, Materials.Parse(floor.RewardMaterials));
        match.CoinsA += floor.RewardCoins;
        match.DropsA = Materials.Format(Materials.Parse($"{match.DropsA},{floor.RewardMaterials}"));
    }

    public static async Task<string> OpponentName(RuneDbContext db, CombatMatch match)
    {
        var floor = await db.GauntletRuns.AsNoTracking().Where(x => x.MatchId == match.Id).Select(x => (int?)x.MatchFloor).FirstOrDefaultAsync();
        return floor is int n ? $"The Shade · Floor {n}" : "The Gauntlet Shade";
    }
}
