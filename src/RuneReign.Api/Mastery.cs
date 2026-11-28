using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;

namespace RuneReign.Api;

// Mastery and season-reward amounts. Read from the GameSettings table, so they can be tuned on the admin page.
public sealed record MasterySettings(int MasteryWinXp, int MasteryLossXp, int MasteryLevelCoins,
    int SeasonRewardMinMatches, int SeasonRewardCoins, int SeasonRewardGems);

// Class mastery: a separate 1-10 track per class, filled by PvP duels played with that class.
// Account XP (Progression) measures how much you play; mastery measures how much you play one class.
public static class Mastery
{
    public const int MaxLevel = 10;
    public static MasterySettings Settings { get; private set; } = Defaults;
    public static MasterySettings Defaults => new(40, 15, 50, 10, 100, 5);

    // Settings rows added on first start; existing values are never overwritten.
    public static readonly (string Key, string Value, string Description)[] SettingRows =
    [
        ("MasteryWinXp", "40", "Class mastery XP for winning a ranked, casual or friend duel. A draw gives the average of win and loss."),
        ("MasteryLossXp", "15", "Class mastery XP for finishing a ranked, casual or friend duel you lost."),
        ("MasteryLevelCoins", "50", "Coins for reaching a mastery level, multiplied by the level (level 4 pays 4x)."),
        ("SeasonRewardMinMatches", "10", "Ranked matches a player needs in a season to get a reward when the Wheel turns."),
        ("SeasonRewardCoins", "100", "Season reward coins for the lowest league. Each league higher adds this much again."),
        ("SeasonRewardGems", "5", "Season reward gems for the lowest league. Each league higher adds this much again.")
    ];

    public static void Load(Dictionary<string, string> s)
    {
        var d = Defaults;
        int Get(string key, int fallback) => s.TryGetValue(key, out var raw) && int.TryParse(raw, out var v) ? Math.Max(0, v) : fallback;
        Settings = new MasterySettings(Get("MasteryWinXp", d.MasteryWinXp), Get("MasteryLossXp", d.MasteryLossXp), Get("MasteryLevelCoins", d.MasteryLevelCoins),
            Get("SeasonRewardMinMatches", d.SeasonRewardMinMatches), Get("SeasonRewardCoins", d.SeasonRewardCoins), Get("SeasonRewardGems", d.SeasonRewardGems));
    }

    // XP from this level to the next: 100 at level 1, 200 at level 2, ... 900 at level 9 (4,500 in all).
    public static int XpToNext(int level) => 100 * level;

    public static int LevelFor(int xp)
    {
        var level = 1;
        while (level < MaxLevel && xp >= XpToNext(level)) { xp -= XpToNext(level); level++; }
        return level;
    }

    // Titles at a few milestones; the highest one reached is what the profile shows.
    private static readonly (int Level, string Rank)[] Titles = [(3, "Initiate"), (5, "Adept"), (7, "Master"), (10, "Grandmaster")];

    public static string? TitleFor(string className, int level) =>
        Titles.Where(x => x.Level <= level).Select(x => $"{className} {x.Rank}").LastOrDefault();

    // Reached only at max level. Stored now; the cosmetics system will turn it into a real frame later.
    public static string FrameKeyFor(string className) => $"frame-mastery-{className.ToLowerInvariant()}";

    // What reaching one level pays. Rebuilt from the level, like LevelUpDto, so it needs nothing stored per level.
    public static object LevelReward(string className, int level) => new
    {
        className,
        level,
        coins = level * Settings.MasteryLevelCoins,
        title = Titles.Any(x => x.Level == level) ? TitleFor(className, level) : null,
        frameKey = level == MaxLevel ? FrameKeyFor(className) : null
    };

    // Only real PvP counts (Draft and Weekly Trials included). The Shade, the tutorial and the Gauntlet do not.
    public static bool Counts(CombatMatch match) =>
        match.ShadeDifficulty is null && match.Mode is DuelMode.Ranked or DuelMode.Casual or DuelMode.Friend or DuelMode.Draft or DuelMode.Trial;

    public static int DuelXp(Guid playerId, Guid? winnerId)
    {
        var s = Settings;
        return winnerId is null ? (s.MasteryWinXp + s.MasteryLossXp) / 2 : winnerId == playerId ? s.MasteryWinXp : s.MasteryLossXp;
    }

    // Adds mastery XP for the class played and pays every level crossed. Returns the XP given and the new level (0 if no level-up).
    public static async Task<(int Xp, int NewLevel)> Award(RuneDbContext db, Player player, string className, Guid? winnerId)
    {
        var xp = DuelXp(player.Id, winnerId);
        if (xp <= 0) return (0, 0);
        var row = await db.PlayerMasteries.FindAsync(player.Id, className);
        if (row is null) db.PlayerMasteries.Add(row = new PlayerMastery { PlayerId = player.Id, ClassName = className });
        var before = LevelFor(row.Xp);
        row.Xp += xp;
        var after = LevelFor(row.Xp);
        if (after <= before) return (xp, 0);
        for (var level = before + 1; level <= after; level++) player.Coins += level * Settings.MasteryLevelCoins;
        if (after == MaxLevel) row.FrameKey ??= FrameKeyFor(className);
        return (xp, after);
    }

    // Every class, in order. The player's own class shows progress; the others are locked, since class is chosen once.
    public static async Task<object> Overview(RuneDbContext db, Player player, GameRules rules)
    {
        var rows = await db.PlayerMasteries.AsNoTracking().Where(x => x.PlayerId == player.Id).ToListAsync();
        var tracks = rules.Classes.Select(c =>
        {
            var row = rows.FirstOrDefault(x => x.ClassName == c.Name);
            var total = row?.Xp ?? 0;
            var level = LevelFor(total);
            var left = total;
            for (var l = 1; l < level; l++) left -= XpToNext(l);
            return new
            {
                className = c.Name,
                locked = player.ClassName != c.Name && row is null,
                level,
                xp = left,
                xpToNext = level >= MaxLevel ? 0 : XpToNext(level),
                totalXp = total,
                maxLevel = level >= MaxLevel,
                title = TitleFor(c.Name, level),
                frameKey = row?.FrameKey,
                rewards = Enumerable.Range(2, MaxLevel - 1).Select(l => LevelReward(c.Name, l))
            };
        }).ToList();
        var best = tracks.Where(x => x.title is not null).OrderByDescending(x => x.level).FirstOrDefault();
        return new { maxLevel = MaxLevel, title = best?.title, tracks };
    }

    // ---- Season rewards, paid when the Wheel turns ----

    public static string BadgeKey(string season, int league) => $"season-{season}-league-{league}";

    // Pays everyone who played enough ranked matches in the season that just ended, by the league they finished in,
    // and sends each a letter. Call before leagues are reset. A player already paid for this season is skipped,
    // and the (player, season) key makes a second payment impossible even if two turns race.
    public static async Task PaySeasonRewards(RuneDbContext db, IReadOnlyList<Player> players, GameRules rules, string season)
    {
        var s = Settings;
        var alreadyPaid = (await db.SeasonRewards.Where(x => x.Season == season).Select(x => x.PlayerId).ToListAsync()).ToHashSet();
        var lowest = rules.Leagues.Count == 0 ? 10 : rules.Leagues.Max(x => x.Number);
        var now = DateTime.UtcNow;
        foreach (var player in players.Where(x => !x.Banned && x.SeasonMatches >= Math.Max(1, s.SeasonRewardMinMatches) && !alreadyPaid.Contains(x.Id)))
        {
            // League 1 is the top. The lowest league pays one step; each league above adds one more.
            var steps = Math.Max(1, lowest + 1 - player.League);
            var reward = new SeasonReward
            {
                PlayerId = player.Id, Season = season, League = player.League, Matches = player.SeasonMatches,
                Coins = steps * s.SeasonRewardCoins, Gems = steps * s.SeasonRewardGems, BadgeKey = BadgeKey(season, player.League), PaidAtUtc = now
            };
            db.SeasonRewards.Add(reward);
            player.Coins += reward.Coins;
            player.Gems += reward.Gems;
            var leagueName = rules.Leagues.FirstOrDefault(x => x.Number == player.League)?.Name ?? $"League {player.League}";
            db.PlayerMessages.Add(new PlayerMessage
            {
                Id = Guid.NewGuid(), PlayerId = player.Id, Sender = "The Rune Council", CreatedAtUtc = now,
                Subject = $"Season {season} rewards",
                Body = $"The Wheel has turned. You finished season {season} in {leagueName} after {player.SeasonMatches} matches. " +
                       $"Your reward: {reward.Coins} coins, {reward.Gems} gems and the {leagueName} season badge. It is already in your wallet."
            });
        }
    }

    public static async Task<object[]> Badges(RuneDbContext db, Guid playerId) =>
        (await db.SeasonRewards.AsNoTracking().Where(x => x.PlayerId == playerId).OrderByDescending(x => x.Season).ToListAsync())
        .Select(x => (object)new { x.Season, x.League, x.BadgeKey }).ToArray();
}
