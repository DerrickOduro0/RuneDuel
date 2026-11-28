using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;

namespace RuneReign.Api;

// Weekly Rune Trials on the server: which trial is live, the admin override, starting a trial duel,
// and the weekly coin bonus. The rule sets themselves live in RuneReign.Domain.WeeklyTrials.
public static class TrialSupport
{
    public const string ArenaKey = "trial";
    public const string OverrideKey = "TrialOverride";

    // Settings rows added on first start; existing values are never overwritten.
    public static readonly (string Key, string Value, string Description)[] SettingRows =
    [
        (OverrideKey, "", "Force this week's Rune Trial by key (" + string.Join(", ", WeeklyTrials.All.Select(x => x.Key)) + "). Leave empty to rotate by ISO week."),
        ("TrialBonusCoins", "40", "Extra coins for each of a player's first TrialBonusWins Rune Trial wins each week."),
        ("TrialBonusWins", "3", "How many Rune Trial wins each week earn TrialBonusCoins.")
    ];

    public static string? Override { get; private set; }
    public static int BonusCoins { get; private set; } = 40;
    public static int BonusWins { get; private set; } = 3;

    public static void Load(Dictionary<string, string> s)
    {
        int Get(string key, int fallback) => s.TryGetValue(key, out var raw) && int.TryParse(raw, out var v) ? Math.Max(0, v) : fallback;
        Override = s.TryGetValue(OverrideKey, out var key) && WeeklyTrials.Find(key.Trim()) is not null ? key.Trim() : null;
        BonusCoins = Get("TrialBonusCoins", 40);
        BonusWins = Get("TrialBonusWins", 3);
    }

    public static TrialRule Current(DateTime utc) => WeeklyTrials.ForWeek(utc, Override);

    // The rules for this round of a duel. Only trial duels have any; the key stored on the match wins over the
    // current week, so a duel started on Sunday night keeps its rules after the Monday rotation.
    public static TrialRoundEffects? RoundEffects(CombatMatch match) =>
        WeeklyTrials.Find(match.TrialKey) is { } rule ? rule.ForRound(match.Turn) : null;

    // Wild Runes: the rune reroll (already once per turn) costs nothing.
    public static bool FreeReroll(CombatMatch match) => WeeklyTrials.Find(match.TrialKey)?.FreeReroll == true;

    // Fixes this week's trial on a new duel and applies its starting HP and mana. Run after talismans,
    // so Iron Seal's -2 HP still applies on top of Glass Mages.
    public static CombatMatch WithTrial(this CombatMatch match, TrialRule rule)
    {
        match.TrialKey = rule.Key;
        match.HpA = Math.Max(1, match.HpA - (30 - rule.StartHp));
        match.HpB = Math.Max(1, match.HpB - (30 - rule.StartHp));
        match.ManaA = Math.Min(CombatEngine.ManaCap, match.ManaA + rule.StartManaBonus);
        match.ManaB = Math.Min(CombatEngine.ManaCap, match.ManaB + rule.StartManaBonus);
        return match;
    }

    public static object Dto(TrialRule rule, DateTime utc)
    {
        var rotates = WeeklyTrials.NextRotationUtc(utc);
        return new
        {
            key = rule.Key, name = rule.Name, rule = rule.Rule, description = rule.Description, maxHp = rule.StartHp,
            rotatesAtUtc = rotates, rotatesInSeconds = (int)Math.Max(0, (rotates - utc).TotalSeconds),
            overridden = Override is not null
        };
    }

    // The weekly bonus for a trial win: paid for a player's first BonusWins trial wins since Monday. Call before this
    // match is marked complete in the database, so it does not count itself.
    public static async Task<int> WinBonus(RuneDbContext db, CombatMatch match, Guid playerId)
    {
        if (BonusCoins <= 0 || BonusWins <= 0) return 0;
        var since = WeeklyTrials.WeekStartUtc(DateTime.UtcNow);
        var earlier = await db.CombatMatches.CountAsync(x => x.Id != match.Id && x.Mode == DuelMode.Trial && x.ResultsApplied
            && x.WinnerId == playerId && x.CompletedAtUtc != null && x.CompletedAtUtc >= since);
        return earlier < BonusWins ? BonusCoins : 0;
    }

    // Trial wins this week, for the Arena card's "2 of 3 bonus wins" line.
    public static Task<int> WinsThisWeek(RuneDbContext db, Guid playerId)
    {
        var since = WeeklyTrials.WeekStartUtc(DateTime.UtcNow);
        return db.CombatMatches.CountAsync(x => x.Mode == DuelMode.Trial && x.ResultsApplied && x.WinnerId == playerId
            && x.CompletedAtUtc != null && x.CompletedAtUtc >= since);
    }
}
