using Microsoft.EntityFrameworkCore;

namespace RuneReign.Api;

public sealed class Player
{
    public Guid Id { get; set; }
    public required string Username { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    // Raised to end every login token issued before (new password, ban, sign out other devices).
    public int SessionVersion { get; set; }
    public string? ClassName { get; set; }
    public int League { get; set; } = 10;
    public int Points { get; set; }
    public int SeasonWins { get; set; }
    public int SeasonMatches { get; set; }
    public int SkillRating { get; set; } = 1000;
    public int Coins { get; set; }
    public int Gems { get; set; }
    public int StoryChapter { get; set; }
    public bool TutorialDone { get; set; }
    // Admins can open the admin page. Set from the Admin:Users setting when the server starts.
    public bool IsAdmin { get; set; }
    // A banned player cannot log in or use the game.
    public bool Banned { get; set; }
    // Set the first time the player's wallet, starter relics and welcome letter are created.
    public DateTime? RealmInitializedAtUtc { get; set; }
    // When the account was made, and when the player last opened the game.
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastSeenAtUtc { get; set; }
    // Experience: every duel adds some and it never goes down. The level comes from it (see Progression).
    public int Xp { get; set; }
    // Profile: an uploaded picture (a row in UploadedFiles) and a short line the player writes.
    public string? AvatarFile { get; set; }
    public string Motto { get; set; } = "";
    // PvP wins in a row (ranked and casual), the best run so far, and the best league ever reached (1 is the top).
    public int WinStreak { get; set; }
    public int BestWinStreak { get; set; }
    public int BestLeague { get; set; } = 10;
    // Forgot password: a hash of the emailed reset code (never the code itself), when it stops working and when it was sent.
    public string? ResetTokenHash { get; set; }
    public DateTime? ResetExpiresAtUtc { get; set; }
    public DateTime? ResetSentAtUtc { get; set; }
    // Set when the player deletes their account. The row stays, emptied of personal details, so opponents' duel history still adds up.
    public DateTime? DeletedAtUtc { get; set; }
    // Google's permanent id for the player's Google account, once they sign in with Google. Null for password-only accounts.
    // Accounts made with Google have no password (PasswordHash is empty) until the player sets one.
    public string? GoogleSub { get; set; }
}

// A player telling the admins about someone else (a rude name, cheating...). Admins close it from the Reports tab.
public sealed class PlayerReport
{
    public Guid Id { get; set; }
    public Guid ReporterId { get; set; }
    public Guid ReportedId { get; set; }
    public required string Reason { get; set; }
    public string Note { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public string? ResolvedBy { get; set; }
}

public sealed class MatchQueueEntry
{
    public Guid Id { get; set; }
    public Guid PlayerId { get; set; }
    public DateTime JoinedAtUtc { get; set; }
    public DateTime? LastHeartbeatUtc { get; set; }
    public bool Matched { get; set; }
    public Guid? OpponentId { get; set; }
    public Guid? CombatMatchId { get; set; }
    // "ranked" or "casual". Players are only paired with someone searching for the same mode.
    public string Mode { get; set; } = DuelMode.Ranked;
}

public static class DuelMode
{
    public const string Ranked = "ranked";
    public const string Casual = "casual";
    public const string Friend = "friend";
    // Casual rules and pay, plus a ban phase before turn 1 where each player removes one rune from the opponent's die.
    public const string Draft = "draft";
    // Weekly Rune Trial: casual stakes, with this week's rule set (see TrialSupport).
    public const string Trial = "trial";
    // A Shade duel on a floor of the retired Shade Gauntlet. Kept so duels from before the Tower still read and settle.
    public const string Gauntlet = "gauntlet";
    // A Shade duel on a floor of the Tower. Like practice, it never touches league points or rating.
    public const string Tower = "tower";
    public static bool IsQueueMode(string? value) => value is Ranked or Casual or Draft or Trial;
    // Modes that pay coins but never touch league points or rating.
    public static bool PaysLikeCasual(string? value) => value is Casual or Draft or Trial;
}

// A private invitation. The host shares the code; whoever enters it first starts a duel with the host.
public sealed class FriendChallenge
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public Guid HostId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public Guid? CombatMatchId { get; set; }
    // Set when the challenge was sent straight to a friend; they see it as an invite. Anyone with the code can still join.
    public Guid? InviteeId { get; set; }
}

// A friend request, and once accepted, a friendship. One row per pair of players.
public sealed class Friendship
{
    public Guid Id { get; set; }
    public Guid RequesterId { get; set; }
    public Guid AddresseeId { get; set; }
    public bool Accepted { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? AcceptedAtUtc { get; set; }
}

public sealed class CombatMatch
{
    public Guid Id { get; set; }
    public Guid PlayerAId { get; set; }
    public Guid PlayerBId { get; set; }
    public string ClassA { get; set; } = "";
    public string ClassB { get; set; } = "";
    public int HpA { get; set; } = 30;
    public int HpB { get; set; } = 30;
    public int ShieldA { get; set; }
    public int ShieldB { get; set; }
    public int ManaA { get; set; }
    public int ManaB { get; set; }
    public int Turn { get; set; } = 1;
    public string? PendingA { get; set; }
    public string? PendingB { get; set; }
    public int PendingD8AdjustmentA { get; set; }
    public int PendingD8AdjustmentB { get; set; }
    public bool PendingRerollA { get; set; }
    public bool PendingRerollB { get; set; }
    public string? PendingFormA { get; set; }
    public string? PendingFormB { get; set; }
    public bool AcceptedA { get; set; }
    public bool AcceptedB { get; set; }
    // Set while the match is waiting for both players to press Enter Match; null once combat has begun.
    public DateTime? AcceptDeadlineUtc { get; set; }
    // The last time each player's client looked at the duel, used to spot a player who has left.
    public DateTime? LastSeenA { get; set; }
    public DateTime? LastSeenB { get; set; }
    // When this turn's dice were rolled. A player who has not declared by then plus TurnSeconds gets a random state.
    public DateTime? TurnStartedUtc { get; set; }
    // Turns in a row each player let the timer run out. Reaching MissedTurnsForfeit loses the duel.
    public int MissedTurnsA { get; set; }
    public int MissedTurnsB { get; set; }
    // Draft mode: set while both players pick a ban, null once the bans are in and turn 1 is rolled.
    public DateTime? BanDeadlineUtc { get; set; }
    // The rune removed from each player's die for the whole duel. BannedRuneA was chosen by B, BannedRuneB by A.
    // Null while that ban has not been picked yet (and always, outside Draft).
    public string? BannedRuneA { get; set; }
    public string? BannedRuneB { get; set; }
    // Each player's capped equipment bonuses, fixed when the duel was made: "power,guard,vigor,focus,grit".
    public string BonusesA { get; set; } = "";
    public string BonusesB { get; set; } = "";
    // Set for a practice duel against the Shade ("easy" or "hard"). Practice duels never change league or rating; they count only for the Shade missions.
    public string? ShadeDifficulty { get; set; }
    // Talismans, fixed when the duel starts. Uses = charges spent; Flags = short-lived state;
    // Fired = the talisman that went off in the last round (shown in the round banner).
    public string? TalismanA { get; set; }
    public string? TalismanB { get; set; }
    public int TalismanUsesA { get; set; }
    public int TalismanUsesB { get; set; }
    public string TalismanFlagsA { get; set; } = "";
    public string TalismanFlagsB { get; set; } = "";
    public string? TalismanFiredA { get; set; }
    public string? TalismanFiredB { get; set; }
    // Lasting rune effects on each mage (Burn, Chill, Mark, Soul, a pending Echo...), as MageEffects.Encode() writes them.
    public string EffectsA { get; set; } = "";
    public string EffectsB { get; set; } = "";
    // "ranked", "casual" or "friend". Only ranked duels change league points and rating.
    public string Mode { get; set; } = DuelMode.Ranked;
    // The Weekly Rune Trial this duel is played under, fixed when it starts so it survives the weekly rotation. Null outside trials.
    public string? TrialKey { get; set; }
    // Rematch requests after the duel ends (casual and friend duels only), and the duel they started.
    public bool RematchA { get; set; }
    public bool RematchB { get; set; }
    public Guid? RematchMatchId { get; set; }
    // The dice on the table this turn. They are rolled at the start of the turn and both players can see them.
    public string? RuneA { get; set; }
    public string? FormA { get; set; }
    public string? RuneB { get; set; }
    public string? FormB { get; set; }
    // Each player's last few declared states, oldest first: "Break,Flow,Bind".
    public string StatesA { get; set; } = "";
    public string StatesB { get; set; } = "";
    // What the duel changed for each player, kept for the results screen and match history.
    public int PointsDeltaA { get; set; }
    public int PointsDeltaB { get; set; }
    public int LeagueChangeA { get; set; }
    public int LeagueChangeB { get; set; }
    public int RatingDeltaA { get; set; }
    public int RatingDeltaB { get; set; }
    public int CoinsA { get; set; }
    public int CoinsB { get; set; }
    // XP each player got for this duel, and the level they reached if it levelled them up (0 if not).
    public int XpA { get; set; }
    public int XpB { get; set; }
    public int LevelUpA { get; set; }
    public int LevelUpB { get; set; }
    // Class mastery XP and the mastery level reached (0 if none), kept for the results screen.
    public int MasteryXpA { get; set; }
    public int MasteryXpB { get; set; }
    public int MasteryLevelUpA { get; set; }
    public int MasteryLevelUpB { get; set; }
    // Crafting materials each player got for this duel ("iron-ore:3,bone-shard:2").
    public string DropsA { get; set; } = "";
    public string DropsB { get; set; } = "";
    public string UsedRunesA { get; set; } = "";
    public string UsedRunesB { get; set; } = "";
    public string LastLog { get; set; } = "The dice are rolled. Read the table, then declare your state.";
    public string? LastRollA { get; set; }
    public string? LastRollB { get; set; }
    public Guid? WinnerId { get; set; }
    public bool IsDraw { get; set; }
    public bool ResultsApplied { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

// One resolved turn of a duel, for replays in the match history.
public sealed class CombatRound
{
    public Guid Id { get; set; }
    public Guid MatchId { get; set; }
    public int Turn { get; set; }
    public string RuneA { get; set; } = "";
    public string FormA { get; set; } = "";
    public string StateA { get; set; } = "";
    public string RuneB { get; set; } = "";
    public string FormB { get; set; } = "";
    public string StateB { get; set; } = "";
    public int HpA { get; set; }
    public int HpB { get; set; }
    public string Log { get; set; } = "";
    // Added for replays. Null on rounds saved before replays existed, which then fall back to HP changes.
    // Shield and mana are each side's values after the round; Damage is HP lost to the other side's spell, after shields.
    public int? ShieldA { get; set; }
    public int? ShieldB { get; set; }
    public int? ManaA { get; set; }
    public int? ManaB { get; set; }
    public int? DamageToA { get; set; }
    public int? DamageToB { get; set; }
    public string? TalismanFiredA { get; set; }
    public string? TalismanFiredB { get; set; }
    // How each side shaped its dice before declaring: rerolled, paid to pick the D8 face, or shifted it (Fateweaver).
    public bool RerolledA { get; set; }
    public bool RerolledB { get; set; }
    public bool PickedFormA { get; set; }
    public bool PickedFormB { get; set; }
    public int ShiftA { get; set; }
    public int ShiftB { get; set; }
    // Each side's lasting effects after the round. Null on rounds saved before rune effects existed.
    public string? EffectsA { get; set; }
    public string? EffectsB { get; set; }
}

public sealed class HallOfFameEntry
{
    public Guid Id { get; set; }
    public required string Username { get; set; }
    public required string SeasonName { get; set; }
    public int League { get; set; }
    public int Matches { get; set; }
    public DateTime CrownedAtUtc { get; set; }
}

/* ---------- Game content (seeded on first start, then read from the database) ---------- */

public sealed class GameSetting
{
    public required string Key { get; set; }
    public required string Value { get; set; }
    public string Description { get; set; } = "";
}

public sealed class GameClass
{
    public required string Name { get; set; }
    public required string Playstyle { get; set; }
    public required string CoreRule { get; set; }
    public int SortOrder { get; set; }
}

public sealed class ClassRune
{
    public int Id { get; set; }
    public required string ClassName { get; set; }
    public required string Name { get; set; }
    public required string Meaning { get; set; }
    public required string Symbol { get; set; }
    public int SortOrder { get; set; }
}

public sealed class LeagueTier
{
    public int Number { get; set; }
    public required string Name { get; set; }
}

public sealed class SpellForm
{
    public required string Name { get; set; }
    public int Face { get; set; }
    public required string State { get; set; }
    public required string Blurb { get; set; }
}

public sealed class CombatStateInfo
{
    public required string Name { get; set; }
    public required string Beats { get; set; }
    public required string LosesTo { get; set; }
    public int SortOrder { get; set; }
}

public sealed class GameTip
{
    public int Id { get; set; }
    public required string Text { get; set; }
    public int SortOrder { get; set; }
}

// One climb of the Shade Gauntlet. A player has at most one active run. Floor is the floor being fought
// (or next to fight); Hp is what the player carries into it. Rewards already paid are kept on the run for display.
public sealed class GauntletRun
{
    public Guid Id { get; set; }
    public Guid PlayerId { get; set; }
    // "active", "lost", "won" (cleared every floor) or "abandoned".
    public string Status { get; set; } = GauntletStatus.Active;
    public int Floor { get; set; } = 1;
    public int FloorsCleared { get; set; }
    public int Hp { get; set; } = 30;
    // The latest floor duel and the floor it was fought on. It is settled once the run moves past that floor or ends.
    public Guid? MatchId { get; set; }
    public int MatchFloor { get; set; }
    public int CoinsEarned { get; set; }
    public string MaterialsEarned { get; set; } = "";
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAtUtc { get; set; }
}

public static class GauntletStatus
{
    public const string Active = "active";
    public const string Lost = "lost";
    public const string Won = "won";
    public const string Abandoned = "abandoned";
}

// One floor of the Tower, built on the admin page. Floors 1 to 100; a number with no row shows as "coming soon".
// ShadeGear is the Shade's attribute points, encoded like CombatMatch.BonusesB (see Equipment.Encode).
public sealed class TowerFloor
{
    public int Number { get; set; }
    public string Name { get; set; } = "";
    // easy, hard or master: which Shade brain the floor uses.
    public string Difficulty { get; set; } = "easy";
    // The rule text players read for the floor.
    public string Modifier { get; set; } = "";
    public int ShadeShield { get; set; }
    public int ShadeMana { get; set; }
    public string ShadeGear { get; set; } = "";
    public int PlayerHpPenalty { get; set; }
    // Paid once per player, the first time they clear the floor.
    public int RewardCoins { get; set; }
    public int RewardGems { get; set; }
    public string RewardMaterials { get; set; } = "";
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

// A floor a player has cleared. One row per player and floor, so first-clear rewards can only be paid once.
public sealed class TowerClear
{
    public Guid PlayerId { get; set; }
    public int Floor { get; set; }
    public DateTime FirstClearedAtUtc { get; set; } = DateTime.UtcNow;
    // Wins on this floor, the first clear included.
    public int Wins { get; set; }
    // Cleared in the old Shade Gauntlet and carried into the Tower (its rewards were paid there).
    public bool CarriedOver { get; set; }
}

// One Tower floor duel: which floor the match is for, and how it ended.
public sealed class TowerDuel
{
    public Guid MatchId { get; set; }
    public Guid PlayerId { get; set; }
    public int Floor { get; set; }
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? SettledAtUtc { get; set; }
    public bool Won { get; set; }
    // True when this win was the floor's first clear and paid its rewards.
    public bool FirstClear { get; set; }
}

public sealed class ArenaMode
{
    public required string Key { get; set; }
    public required string Title { get; set; }
    public required string Tag { get; set; }
    public required string Description { get; set; }
    public required string Icon { get; set; }
    public bool IsLive { get; set; }
    public int SortOrder { get; set; }
}

public sealed class ItemDefinition
{
    public required string Key { get; set; }
    public required string Name { get; set; }
    public required string Kind { get; set; }
    public required string Icon { get; set; }
    public string Description { get; set; } = "";
    public int PriceCoins { get; set; }
    public int PriceGems { get; set; }
    public bool InShop { get; set; }
    public bool IsStarter { get; set; }
    // Attribute points this item gives while equipped.
    public int Power { get; set; }
    public int Guard { get; set; }
    public int Vigor { get; set; }
    public int Focus { get; set; }
    public int Grit { get; set; }
    public int Edge { get; set; }
    public int Pierce { get; set; }
    public int Insight { get; set; }
    public int Resolve { get; set; }
    // common, rare or epic
    public string Rarity { get; set; } = "common";
    // Picture shown for the item. Empty means /items/{Key}.png in the front end's public folder.
    // Set it to any URL (for example a CDN) to use a different image.
    public string Image { get; set; } = "";
    public int SortOrder { get; set; }
}

public sealed class AttributeDefinition
{
    public required string Key { get; set; }
    public required string Name { get; set; }
    public required string Icon { get; set; }
    public required string Effect { get; set; }
    public int Cap { get; set; }
    public int SortOrder { get; set; }
}

public sealed class EquipmentSlot
{
    public required string Key { get; set; }
    public required string Name { get; set; }
    public int SortOrder { get; set; }
}

public sealed class Objective
{
    public required string Key { get; set; }
    // quest, mission, or reward
    public required string Kind { get; set; }
    public required string Name { get; set; }
    public required string Task { get; set; }
    // A key from RealmEndpoints.Metrics: season_matches, season_wins, matches_today, wins_today, login, promotions,
    // shade_duels_today, friend_duels_season, tower_floors_today, tower_wins_season, tower_clears_season, tower_highest,
    // best_win_streak, items_owned, talismans_owned, level, missions_claimed_today
    public required string Metric { get; set; }
    public int Target { get; set; } = 1;
    // once, daily, or season
    public required string Repeat { get; set; }
    public int RewardCoins { get; set; }
    public int RewardGems { get; set; }
    public int SortOrder { get; set; }
}

public sealed class StoryChapterDefinition
{
    public int Number { get; set; }
    public required string Title { get; set; }
    public required string Body { get; set; }
    public int UnlockMatches { get; set; }
}

/* ---------- Per-player records ---------- */

public sealed class PlayerSettings
{
    public Guid PlayerId { get; set; }
    public bool ReduceMotion { get; set; }
    public bool DamageNumbers { get; set; } = true;
    public bool DiceAnimation { get; set; } = true;
    public bool CompactHud { get; set; }
    // Notification switches, stored as opt-outs so every kind starts on (see PushSettings).
    public bool NoTurnPush { get; set; }
    public bool NoMatchPush { get; set; }
    public bool NoChallengePush { get; set; }
    public bool NoTimerPush { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

// A talisman for sale or crafted. Its behaviour is in RuneReign.Domain.Talismans, keyed by Key;
// these rows hold the names, text, price and an on/off switch for balance.
public sealed class TalismanDefinition
{
    public required string Key { get; set; }
    public required string Name { get; set; }
    public required string Effect { get; set; }
    public string Drawback { get; set; } = "";
    public string Icon { get; set; } = "\u2727";
    public string Rarity { get; set; } = "common";
    // Power points against the budget (Common 3, Rare 4, Epic 5).
    public int Budget { get; set; } = 3;
    public int PriceCoins { get; set; }
    public bool Enabled { get; set; } = true;
    // Allowed in ranked duels.
    public bool Ranked { get; set; } = true;
    public int SortOrder { get; set; }
    // How it plays. Rule: the built-in rule it follows (null for the original eight, which follow their own key).
    // The numbers override the rule's defaults; null keeps the default.
    public string? Rule { get; set; }
    public int? Charges { get; set; }
    public int? ManaCost { get; set; }
    public int? HpCost { get; set; }
    public int? StartHp { get; set; }
    public int? StartManaChange { get; set; }
}

public sealed class PlayerTalisman
{
    public Guid Id { get; set; }
    public Guid PlayerId { get; set; }
    public required string TalismanKey { get; set; }
    public bool Equipped { get; set; }
    public DateTime AcquiredAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class PlayerItem
{
    public Guid Id { get; set; }
    public Guid PlayerId { get; set; }
    public required string ItemKey { get; set; }
    public bool Equipped { get; set; }
    public DateTime AcquiredAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class ObjectiveClaim
{
    public Guid Id { get; set; }
    public Guid PlayerId { get; set; }
    public required string ObjectiveKey { get; set; }
    // "" for one-off objectives, the UTC date for daily ones, the season (yyyy-MM) for seasonal ones.
    public required string PeriodKey { get; set; }
    public DateTime ClaimedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class PlayerMessage
{
    public Guid Id { get; set; }
    public Guid PlayerId { get; set; }
    public required string Sender { get; set; }
    public required string Subject { get; set; }
    public required string Body { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAtUtc { get; set; }
}

// Mastery XP a player has earned with one class. One row per player and class, made on their first duel with it.
public sealed class PlayerMastery
{
    public Guid PlayerId { get; set; }
    public string ClassName { get; set; } = "";
    public int Xp { get; set; }
    // Set when the class reaches max mastery. Only stored and shown for now; cosmetics come later.
    public string? FrameKey { get; set; }
}

// What one player was paid when a season ended. The (player, season) key is what stops the Wheel paying twice.
public sealed class SeasonReward
{
    public Guid PlayerId { get; set; }
    public string Season { get; set; } = "";
    public int League { get; set; }
    public int Matches { get; set; }
    public int Coins { get; set; }
    public int Gems { get; set; }
    public string BadgeKey { get; set; } = "";
    public DateTime PaidAtUtc { get; set; } = DateTime.UtcNow;
}

// A picture uploaded from the admin page. Kept in the database so it survives redeploys on hosts with no lasting disk.
public sealed class UploadedFile
{
    public string Name { get; set; } = "";
    public string ContentType { get; set; } = "";
    public byte[] Data { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class RuneDbContext(DbContextOptions<RuneDbContext> options) : DbContext(options)
{
    public DbSet<Player> Players => Set<Player>();
    public DbSet<MatchQueueEntry> MatchQueue => Set<MatchQueueEntry>();
    public DbSet<HallOfFameEntry> HallOfFame => Set<HallOfFameEntry>();
    public DbSet<CombatMatch> CombatMatches => Set<CombatMatch>();
    public DbSet<FriendChallenge> FriendChallenges => Set<FriendChallenge>();
    public DbSet<CombatRound> CombatRounds => Set<CombatRound>();
    public DbSet<GameSetting> GameSettings => Set<GameSetting>();
    public DbSet<GameClass> GameClasses => Set<GameClass>();
    public DbSet<ClassRune> ClassRunes => Set<ClassRune>();
    public DbSet<LeagueTier> LeagueTiers => Set<LeagueTier>();
    public DbSet<SpellForm> SpellForms => Set<SpellForm>();
    public DbSet<CombatStateInfo> CombatStates => Set<CombatStateInfo>();
    public DbSet<GameTip> GameTips => Set<GameTip>();
    public DbSet<ArenaMode> ArenaModes => Set<ArenaMode>();
    public DbSet<ItemDefinition> Items => Set<ItemDefinition>();
    public DbSet<Objective> Objectives => Set<Objective>();
    public DbSet<AttributeDefinition> Attributes => Set<AttributeDefinition>();
    public DbSet<EquipmentSlot> EquipmentSlots => Set<EquipmentSlot>();
    public DbSet<StoryChapterDefinition> StoryChapters => Set<StoryChapterDefinition>();
    public DbSet<PlayerSettings> PlayerSettings => Set<PlayerSettings>();
    public DbSet<PlayerItem> PlayerItems => Set<PlayerItem>();
    public DbSet<TalismanDefinition> Talismans => Set<TalismanDefinition>();
    public DbSet<PlayerTalisman> PlayerTalismans => Set<PlayerTalisman>();
    public DbSet<ObjectiveClaim> ObjectiveClaims => Set<ObjectiveClaim>();
    public DbSet<PlayerMessage> PlayerMessages => Set<PlayerMessage>();
    public DbSet<UploadedFile> UploadedFiles => Set<UploadedFile>();
    public DbSet<Friendship> Friendships => Set<Friendship>();
    public DbSet<ForgeRecipe> ForgeRecipes => Set<ForgeRecipe>();
    public DbSet<MaterialDefinition> Materials => Set<MaterialDefinition>();
    public DbSet<PlayerMaterial> PlayerMaterials => Set<PlayerMaterial>();
    public DbSet<GauntletRun> GauntletRuns => Set<GauntletRun>();
    public DbSet<TowerFloor> TowerFloors => Set<TowerFloor>();
    public DbSet<TowerClear> TowerClears => Set<TowerClear>();
    public DbSet<TowerDuel> TowerDuels => Set<TowerDuel>();
    public DbSet<PlayerMastery> PlayerMasteries => Set<PlayerMastery>();
    public DbSet<SeasonReward> SeasonRewards => Set<SeasonReward>();
    public DbSet<PushSubscriptionRow> PushSubscriptions => Set<PushSubscriptionRow>();
    public DbSet<ArtAsset> ArtAssets => Set<ArtAsset>();
    public DbSet<PlayerReport> PlayerReports => Set<PlayerReport>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<Player>().HasIndex(x => x.Username).IsUnique();
        builder.Entity<Player>().HasIndex(x => x.Email).IsUnique();
        builder.Entity<MatchQueueEntry>().HasIndex(x => new { x.PlayerId, x.Matched });
        builder.Entity<CombatRound>().HasIndex(x => new { x.MatchId, x.Turn });
        builder.Entity<CombatRound>().Property(x => x.RuneA).HasMaxLength(16);
        builder.Entity<CombatRound>().Property(x => x.RuneB).HasMaxLength(16);
        builder.Entity<CombatRound>().Property(x => x.FormA).HasMaxLength(16);
        builder.Entity<CombatRound>().Property(x => x.FormB).HasMaxLength(16);
        builder.Entity<CombatRound>().Property(x => x.StateA).HasMaxLength(8);
        builder.Entity<CombatRound>().Property(x => x.StateB).HasMaxLength(8);
        builder.Entity<CombatRound>().Property(x => x.TalismanFiredA).HasMaxLength(64);
        builder.Entity<CombatRound>().Property(x => x.TalismanFiredB).HasMaxLength(64);
        builder.Entity<CombatRound>().Property(x => x.EffectsA).HasMaxLength(256);
        builder.Entity<CombatRound>().Property(x => x.EffectsB).HasMaxLength(256);
        builder.Entity<CombatMatch>().Property(x => x.EffectsA).HasMaxLength(256);
        builder.Entity<CombatMatch>().Property(x => x.EffectsB).HasMaxLength(256);
        builder.Entity<MatchQueueEntry>().Property(x => x.Mode).HasMaxLength(16);
        builder.Entity<CombatMatch>().Property(x => x.Mode).HasMaxLength(16);
        builder.Entity<FriendChallenge>().HasIndex(x => x.Code).IsUnique();
        builder.Entity<FriendChallenge>().HasIndex(x => x.HostId);
        builder.Entity<FriendChallenge>().HasIndex(x => x.InviteeId);
        builder.Entity<Friendship>().HasIndex(x => new { x.RequesterId, x.AddresseeId }).IsUnique();
        builder.Entity<Friendship>().HasIndex(x => x.AddresseeId);
        builder.Entity<ForgeRecipe>().HasKey(x => x.Key);
        builder.Entity<ForgeRecipe>().Property(x => x.Key).HasMaxLength(64);
        builder.Entity<ForgeRecipe>().Property(x => x.ResultType).HasMaxLength(16);
        builder.Entity<ForgeRecipe>().Property(x => x.ResultKey).HasMaxLength(64);
        builder.Entity<ForgeRecipe>().Property(x => x.Ingredients).HasMaxLength(400);
        builder.Entity<MaterialDefinition>().HasKey(x => x.Key);
        builder.Entity<MaterialDefinition>().Property(x => x.Key).HasMaxLength(64);
        builder.Entity<MaterialDefinition>().Property(x => x.Rarity).HasMaxLength(16);
        builder.Entity<PlayerMaterial>().HasKey(x => new { x.PlayerId, x.MaterialKey });
        builder.Entity<PlayerMaterial>().Property(x => x.MaterialKey).HasMaxLength(64);
        builder.Entity<FriendChallenge>().Property(x => x.Code).HasMaxLength(12);
        builder.Entity<CombatMatch>().HasIndex(x => x.PlayerAId);
        builder.Entity<CombatMatch>().HasIndex(x => x.PlayerBId);

        builder.Entity<GameSetting>().HasKey(x => x.Key);
        builder.Entity<GameSetting>().Property(x => x.Key).HasMaxLength(64);
        builder.Entity<GameClass>().HasKey(x => x.Name);
        builder.Entity<GameClass>().Property(x => x.Name).HasMaxLength(64);
        builder.Entity<ClassRune>().Property(x => x.ClassName).HasMaxLength(64);
        builder.Entity<ClassRune>().HasIndex(x => x.ClassName);
        builder.Entity<LeagueTier>().HasKey(x => x.Number);
        builder.Entity<LeagueTier>().Property(x => x.Number).ValueGeneratedNever();
        builder.Entity<SpellForm>().HasKey(x => x.Name);
        builder.Entity<SpellForm>().Property(x => x.Name).HasMaxLength(32);
        builder.Entity<CombatStateInfo>().ToTable("CombatStates").HasKey(x => x.Name);
        builder.Entity<CombatStateInfo>().Property(x => x.Name).HasMaxLength(16);
        builder.Entity<ArenaMode>().HasKey(x => x.Key);
        builder.Entity<ArenaMode>().Property(x => x.Key).HasMaxLength(32);
        builder.Entity<ItemDefinition>().ToTable("Items").HasKey(x => x.Key);
        builder.Entity<ItemDefinition>().Property(x => x.Key).HasMaxLength(64);
        builder.Entity<ItemDefinition>().Property(x => x.Rarity).HasMaxLength(16);
        builder.Entity<ItemDefinition>().Property(x => x.Image).HasMaxLength(512);
        builder.Entity<AttributeDefinition>().ToTable("Attributes").HasKey(x => x.Key);
        builder.Entity<AttributeDefinition>().Property(x => x.Key).HasMaxLength(16);
        builder.Entity<EquipmentSlot>().HasKey(x => x.Key);
        builder.Entity<EquipmentSlot>().Property(x => x.Key).HasMaxLength(16);
        builder.Entity<Objective>().HasKey(x => x.Key);
        builder.Entity<Objective>().Property(x => x.Key).HasMaxLength(64);
        builder.Entity<StoryChapterDefinition>().ToTable("StoryChapters").HasKey(x => x.Number);
        builder.Entity<StoryChapterDefinition>().Property(x => x.Number).ValueGeneratedNever();

        builder.Entity<PlayerSettings>().HasKey(x => x.PlayerId);
        builder.Entity<PlayerItem>().Property(x => x.ItemKey).HasMaxLength(64);
        builder.Entity<PlayerItem>().HasIndex(x => new { x.PlayerId, x.ItemKey }).IsUnique();
        builder.Entity<TalismanDefinition>().HasKey(x => x.Key);
        builder.Entity<TalismanDefinition>().Property(x => x.Key).HasMaxLength(64);
        builder.Entity<TalismanDefinition>().Property(x => x.Name).HasMaxLength(64);
        builder.Entity<TalismanDefinition>().Property(x => x.Effect).HasMaxLength(300);
        builder.Entity<TalismanDefinition>().Property(x => x.Drawback).HasMaxLength(300);
        builder.Entity<TalismanDefinition>().Property(x => x.Icon).HasMaxLength(16);
        builder.Entity<TalismanDefinition>().Property(x => x.Rarity).HasMaxLength(16);
        builder.Entity<PlayerTalisman>().Property(x => x.TalismanKey).HasMaxLength(64);
        builder.Entity<PlayerTalisman>().HasIndex(x => new { x.PlayerId, x.TalismanKey }).IsUnique();
        builder.Entity<CombatMatch>().Property(x => x.TalismanA).HasMaxLength(64);
        builder.Entity<CombatMatch>().Property(x => x.TalismanB).HasMaxLength(64);
        builder.Entity<CombatMatch>().Property(x => x.TalismanFlagsA).HasMaxLength(64);
        builder.Entity<CombatMatch>().Property(x => x.TalismanFlagsB).HasMaxLength(64);
        builder.Entity<CombatMatch>().Property(x => x.TalismanFiredA).HasMaxLength(64);
        builder.Entity<CombatMatch>().Property(x => x.TalismanFiredB).HasMaxLength(64);
        builder.Entity<ObjectiveClaim>().Property(x => x.ObjectiveKey).HasMaxLength(64);
        builder.Entity<ObjectiveClaim>().Property(x => x.PeriodKey).HasMaxLength(16);
        builder.Entity<ObjectiveClaim>().HasIndex(x => new { x.PlayerId, x.ObjectiveKey, x.PeriodKey }).IsUnique();
        builder.Entity<PlayerMessage>().HasIndex(x => x.PlayerId);
        builder.Entity<UploadedFile>().HasKey(x => x.Name);
        builder.Entity<UploadedFile>().Property(x => x.Name).HasMaxLength(128);
        builder.Entity<UploadedFile>().Property(x => x.ContentType).HasMaxLength(32);
        builder.Entity<GauntletRun>().HasIndex(x => new { x.PlayerId, x.Status });
        builder.Entity<GauntletRun>().HasIndex(x => x.MatchId);
        builder.Entity<GauntletRun>().Property(x => x.Status).HasMaxLength(16);
        builder.Entity<GauntletRun>().Property(x => x.MaterialsEarned).HasMaxLength(400);
        builder.Entity<TowerFloor>().HasKey(x => x.Number);
        builder.Entity<TowerFloor>().Property(x => x.Number).ValueGeneratedNever();
        builder.Entity<TowerFloor>().Property(x => x.Name).HasMaxLength(64);
        builder.Entity<TowerFloor>().Property(x => x.Difficulty).HasMaxLength(16);
        builder.Entity<TowerFloor>().Property(x => x.Modifier).HasMaxLength(300);
        builder.Entity<TowerFloor>().Property(x => x.ShadeGear).HasMaxLength(64);
        builder.Entity<TowerFloor>().Property(x => x.RewardMaterials).HasMaxLength(400);
        builder.Entity<TowerClear>().HasKey(x => new { x.PlayerId, x.Floor });
        builder.Entity<TowerDuel>().HasKey(x => x.MatchId);
        builder.Entity<TowerDuel>().HasIndex(x => new { x.PlayerId, x.StartedAtUtc });
        builder.Entity<PlayerMastery>().HasKey(x => new { x.PlayerId, x.ClassName });
        builder.Entity<PlayerMastery>().Property(x => x.ClassName).HasMaxLength(64);
        builder.Entity<PlayerMastery>().Property(x => x.FrameKey).HasMaxLength(64);
        builder.Entity<SeasonReward>().HasKey(x => new { x.PlayerId, x.Season });
        builder.Entity<SeasonReward>().Property(x => x.Season).HasMaxLength(16);
        builder.Entity<SeasonReward>().Property(x => x.BadgeKey).HasMaxLength(64);
        builder.Entity<SeasonReward>().HasIndex(x => x.Season);
        builder.Entity<ArtAsset>().HasKey(x => new { x.Kind, x.Key });
        builder.Entity<ArtAsset>().Property(x => x.Kind).HasMaxLength(32);
        builder.Entity<ArtAsset>().Property(x => x.Key).HasMaxLength(128);
        builder.Entity<ArtAsset>().Property(x => x.Image).HasMaxLength(512);
        builder.Entity<Player>().Property(x => x.ResetTokenHash).HasMaxLength(64);
        builder.Entity<Player>().Property(x => x.GoogleSub).HasMaxLength(64);
        builder.Entity<Player>().HasIndex(x => x.GoogleSub).IsUnique();
        builder.Entity<PlayerReport>().HasIndex(x => new { x.ResolvedAtUtc, x.CreatedAtUtc });
        builder.Entity<PlayerReport>().HasIndex(x => new { x.ReporterId, x.ReportedId });
        builder.Entity<PlayerReport>().Property(x => x.Reason).HasMaxLength(32);
        builder.Entity<PlayerReport>().Property(x => x.Note).HasMaxLength(300);
        builder.Entity<PlayerReport>().Property(x => x.ResolvedBy).HasMaxLength(20);
        builder.Entity<PushSubscriptionRow>().ToTable("PushSubscriptions");
        builder.Entity<PushSubscriptionRow>().HasIndex(x => x.Endpoint).IsUnique();
        builder.Entity<PushSubscriptionRow>().HasIndex(x => x.PlayerId);
        builder.Entity<PushSubscriptionRow>().Property(x => x.Endpoint).HasMaxLength(1000);
        builder.Entity<PushSubscriptionRow>().Property(x => x.P256dh).HasMaxLength(200);
        builder.Entity<PushSubscriptionRow>().Property(x => x.Auth).HasMaxLength(100);
    }
}
