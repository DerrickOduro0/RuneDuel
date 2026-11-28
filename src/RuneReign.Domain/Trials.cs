using System.Globalization;

namespace RuneReign.Domain;

// What a Weekly Rune Trial changes inside one round's resolution. The defaults are the normal rules,
// so passing None (or nothing) to CombatEngine.Resolve plays a duel exactly as before.
public sealed record TrialRoundEffects(
    int ManaGain = 1,          // mana each mage gains at the start of the round
    int MaxHp = 30,            // healing cannot go above this
    bool NoShields = false,    // shields from runes, forms and gear never build
    int DamageBonus = 0,       // added to every hit that deals damage (Sudden Ruin)
    int TriangleDamage = 2)    // damage the committed clash winner gains
{
    public static readonly TrialRoundEffects None = new();
}

// One week's rule set. Kept as data so a new trial is one more row in WeeklyTrials.All.
public sealed record TrialRule(
    string Key,
    string Name,
    string Rule,               // one short line for the duel badge
    string Description,        // the longer text for the Arena card
    int StartHp = 30,
    int StartManaBonus = 0,
    int ManaGain = 1,
    bool NoShields = false,
    bool FreeReroll = false,   // the first rune reroll each turn costs nothing
    int RuinTurn = 0,          // from this turn on, every hit deals RuinDamage more (0 = off)
    int RuinDamage = 0,
    int TriangleDamage = 2)
{
    public TrialRoundEffects ForRound(int turn) => new(
        ManaGain,
        StartHp,
        NoShields,
        RuinTurn > 0 && turn >= RuinTurn ? RuinDamage : 0,
        TriangleDamage);
}

// The trial rotation: one rule set per ISO week, picked from the week number so every server agrees without storing anything.
public static class WeeklyTrials
{
    public static readonly IReadOnlyList<TrialRule> All =
    [
        new("double-mana", "Double Mana", "Start with +2 mana and gain 2 each turn.",
            "Mana flows freely: every mage starts with 2 extra mana and gains 2 each turn instead of 1. Pick your D8 and reroll often.",
            StartManaBonus: 2, ManaGain: 2),
        new("glass-mages", "Glass Mages", "Both mages start at 20 HP (max 20).",
            "Fragile spellcasters: both mages start at 20 HP and cannot heal above it. Every clash matters.",
            StartHp: 20),
        new("no-shields", "No Shields", "Shields never build. Ward does nothing.",
            "The wards are broken: no rune, form or gear raises a shield this week, and Frostwardens keep nothing. Pure damage races.",
            NoShields: true),
        new("wild-runes", "Wild Runes", "Your first rune reroll each turn is free.",
            "The runes are restless: rerolling your rune die once per turn costs no mana or HP. Hunt for your best face.",
            FreeReroll: true),
        new("sudden-ruin", "Sudden Ruin", "From turn 8, every hit deals +1 damage.",
            "Long duels turn deadly: from turn 8 on, every spell that deals damage deals 1 more. Close it out or brace for ruin.",
            RuinTurn: 8, RuinDamage: 1),
        new("sharp-triangle", "Sharp Triangle", "A committed clash win deals +4 instead of +2.",
            "Reading your foe pays double: winning the clash with a matching form adds 4 damage instead of 2. The shield bonus is unchanged.",
            TriangleDamage: 4)
    ];

    public static TrialRule? Find(string? key) => All.FirstOrDefault(x => x.Key == key);

    // The ISO week's trial, or the override when it names a known trial. ISO weeks start on Monday (UTC here).
    public static TrialRule ForWeek(DateTime utc, string? overrideKey = null) =>
        Find(overrideKey) ?? All[(ISOWeek.GetWeekOfYear(utc) - 1) % All.Count];

    // Monday 00:00 UTC after this one, when the next trial starts.
    public static DateTime NextRotationUtc(DateTime utc)
    {
        var monday = ISOWeek.ToDateTime(ISOWeek.GetYear(utc), ISOWeek.GetWeekOfYear(utc), DayOfWeek.Monday);
        return DateTime.SpecifyKind(monday.AddDays(7), DateTimeKind.Utc);
    }

    // The Monday 00:00 UTC that began this week, used to count this week's trial wins.
    public static DateTime WeekStartUtc(DateTime utc) => NextRotationUtc(utc).AddDays(-7);
}
