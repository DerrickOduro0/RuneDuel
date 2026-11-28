namespace RuneReign.Domain;

// One floor of the Shade Gauntlet: which Shade the player meets and what is stacked against them.
// ShadeGear uses the equipment order: power, guard, vigor, focus, grit, edge, pierce, insight, resolve.
// Rewards are paid the moment the floor is cleared, so a later loss never takes them back.
public sealed record GauntletFloor(
    int Number,
    string Name,
    string Difficulty,
    string Modifier,
    int ShadeShield = 0,
    int ShadeMana = 0,
    int[]? ShadeGear = null,
    int PlayerHpPenalty = 0,
    int RewardCoins = 0,
    string RewardMaterials = "");

// The Shade Gauntlet: a fixed ladder of Shade duels that get harder floor by floor.
//
// HP between floors: the player's HP carries over from the duel they just won, then they recover
// HealBetweenFloors (never above MaxHp). Some floors also take HP away before the duel starts.
// The engine caps HP at 30, so the Shade cannot be given more than 30 HP; it gets shield, mana and gear instead.
// A loss or a draw ends the run.
public static class Gauntlet
{
    public const int MaxHp = 30;
    public const int HealBetweenFloors = 8;
    // A floor's HP penalty never drops the player below this, so a run can always be fought out.
    public const int MinStartHp = 6;

    public static readonly IReadOnlyList<GauntletFloor> Floors =
    [
        new(1, "The Threshold", ShadeBot.Easy, "No tricks. The Shade tests your footing.",
            RewardCoins: 30, RewardMaterials: "mana-dew:1"),
        new(2, "Mistward", ShadeBot.Easy, "The Shade starts behind a 4-point ward.",
            ShadeShield: 4, RewardCoins: 40, RewardMaterials: "mana-dew:1,ash-thread:1"),
        new(3, "Wellspring", ShadeBot.Hard, "The Shade starts with +2 mana.",
            ShadeMana: 2, ShadeGear: [1, 1, 0, 0, 1, 0, 0, 0, 0], RewardCoins: 50, RewardMaterials: "mana-dew:2,bone-shard:1"),
        new(4, "Iron Shade", ShadeBot.Hard, "The Shade wears heavier gear: +2 power, +1 guard.",
            ShadeGear: [2, 1, 0, 0, 1, 0, 0, 0, 0], RewardCoins: 60, RewardMaterials: "mana-dew:2,bone-shard:2"),
        new(5, "Blood Price", ShadeBot.Hard, "You enter 5 HP down.",
            ShadeGear: [1, 1, 0, 0, 1, 0, 0, 0, 0], PlayerHpPenalty: 5, RewardCoins: 75, RewardMaterials: "mana-dew:2,shade-silk:1"),
        new(6, "The Bulwark", ShadeBot.Master, "The Master Shade starts behind a 6-point ward with +2 mana.",
            ShadeShield: 6, ShadeMana: 2, ShadeGear: [1, 1, 1, 0, 1, 0, 0, 0, 0], RewardCoins: 90, RewardMaterials: "shade-silk:1,raven-feather:1"),
        new(7, "Wrath", ShadeBot.Master, "The Master Shade hits harder: +2 power, +1 edge, +1 pierce.",
            ShadeGear: [2, 1, 0, 0, 1, 1, 1, 0, 0], RewardCoins: 110, RewardMaterials: "shade-silk:1,rune-tablet:1"),
        new(8, "The Hollow Crown", ShadeBot.Master, "The last Shade: 8 ward, +3 mana, full gear, and you enter 3 HP down.",
            ShadeShield: 8, ShadeMana: 3, ShadeGear: [2, 2, 1, 0, 2, 1, 1, 0, 1], PlayerHpPenalty: 3, RewardCoins: 150, RewardMaterials: "shade-silk:2,rune-tablet:1,moonstone:1")
    ];

    public static int FloorCount => Floors.Count;

    public static GauntletFloor Floor(int number) => Floors[Math.Clamp(number, 1, Floors.Count) - 1];

    // The HP the player starts a floor with: what they carried in, less the floor's penalty.
    public static int StartHp(int carriedHp, GauntletFloor floor) =>
        Math.Clamp(carriedHp - floor.PlayerHpPenalty, Math.Min(MinStartHp, carriedHp), MaxHp);

    // The HP the player carries to the next floor after winning with hpLeft.
    public static int HpAfterWin(int hpLeft) => Math.Clamp(hpLeft + HealBetweenFloors, 1, MaxHp);
}
