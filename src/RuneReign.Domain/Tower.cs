namespace RuneReign.Domain;

// One floor of the Tower as the game first ships it. The live floors are rows in the database (TowerFloors),
// built and edited on the admin page; these are only the starting set, copied in once.
// ShadeGear uses the equipment order: power, guard, vigor, focus, grit, edge, pierce, insight, resolve.
public sealed record TowerFloorSeed(
    int Number,
    string Name,
    string Difficulty,
    string Modifier,
    int ShadeShield = 0,
    int ShadeMana = 0,
    int[]? ShadeGear = null,
    int PlayerHpPenalty = 0,
    int RewardCoins = 0,
    int RewardGems = 0,
    string RewardMaterials = "");

// The Tower: a climb of up to 100 Shade duels. Each floor is its own duel at full HP (less the floor's penalty),
// a floor opens once the one below is cleared, and a cleared floor can be fought again as often as the player likes.
// First-clear rewards pay out once per floor; retries pay nothing but XP.
public static class Tower
{
    public const int MaxFloors = 100;
    public const int MaxHp = 30;
    // A floor's HP penalty never drops the player below this, so every floor can be fought out.
    public const int MinStartHp = 6;
    public static readonly string[] Difficulties = [ShadeBot.Easy, ShadeBot.Hard, ShadeBot.Master];

    public static int StartHp(int playerHpPenalty) => Math.Clamp(MaxHp - playerHpPenalty, MinStartHp, MaxHp);

    // A floor is open when it is the first, or the floor below it has been cleared.
    public static bool IsUnlocked(int floor, int highestCleared) => floor >= 1 && floor <= highestCleared + 1;

    // The eight floors of the retired Shade Gauntlet become the first eight floors of the Tower.
    public static readonly IReadOnlyList<TowerFloorSeed> Seed =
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
        new(8, "The Hollow Crown", ShadeBot.Master, "8 ward, +3 mana, full gear, and you enter 3 HP down.",
            ShadeShield: 8, ShadeMana: 3, ShadeGear: [2, 2, 1, 0, 2, 1, 1, 0, 1], PlayerHpPenalty: 3, RewardCoins: 150, RewardGems: 5, RewardMaterials: "shade-silk:2,rune-tablet:1,moonstone:1")
    ];
}
