using Microsoft.EntityFrameworkCore;

namespace RuneReign.Api;

// Local development only: keeps an existing SQLite file in step with the model (hosted databases use migrations).
public static class SqliteSchema
{
    public static void EnsureSqliteSchema(RuneDbContext db)
    {
        // EnsureCreated never alters an existing database, so add any column the models gained later.
        // New tables are created from the EF model; IF NOT EXISTS leaves the existing ones alone.
        var script = db.Database.GenerateCreateScript()
            .Replace("CREATE TABLE ", "CREATE TABLE IF NOT EXISTS ")
            .Replace("CREATE UNIQUE INDEX ", "CREATE UNIQUE INDEX IF NOT EXISTS ")
            .Replace("CREATE INDEX ", "CREATE INDEX IF NOT EXISTS ");
        using var connection = db.Database.GetDbConnection();
        connection.Open();
        AddMissingColumns(connection, "Players", new Dictionary<string, string>
        {
            ["Coins"] = "INTEGER NOT NULL DEFAULT 0",
            ["Gems"] = "INTEGER NOT NULL DEFAULT 0",
            ["StoryChapter"] = "INTEGER NOT NULL DEFAULT 0",
            ["RealmInitializedAtUtc"] = "TEXT NULL",
            // Before the CREATE statements below, because its unique index is made there.
            ["GoogleSub"] = "TEXT NULL"
        });
        foreach (var statement in script.Split(";", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!statement.StartsWith("CREATE", StringComparison.OrdinalIgnoreCase)) continue;
            using var create = connection.CreateCommand();
            create.CommandText = statement;
            create.ExecuteNonQuery();
        }
        AddMissingColumns(connection, "Players", new Dictionary<string, string>
        {
            ["TutorialDone"] = "INTEGER NOT NULL DEFAULT 0",
            ["IsAdmin"] = "INTEGER NOT NULL DEFAULT 0",
            ["Banned"] = "INTEGER NOT NULL DEFAULT 0",
            ["CreatedAtUtc"] = "TEXT NOT NULL DEFAULT '2026-11-01 00:00:00'",
            ["LastSeenAtUtc"] = "TEXT NULL",
            ["Xp"] = "INTEGER NOT NULL DEFAULT 0",
            ["AvatarFile"] = "TEXT NULL",
            ["Motto"] = "TEXT NOT NULL DEFAULT ''",
            ["WinStreak"] = "INTEGER NOT NULL DEFAULT 0",
            ["BestWinStreak"] = "INTEGER NOT NULL DEFAULT 0",
            ["BestLeague"] = "INTEGER NOT NULL DEFAULT 10",
            ["SessionVersion"] = "INTEGER NOT NULL DEFAULT 0",
            ["ResetTokenHash"] = "TEXT NULL",
            ["ResetExpiresAtUtc"] = "TEXT NULL",
            ["ResetSentAtUtc"] = "TEXT NULL",
            ["DeletedAtUtc"] = "TEXT NULL"
        });
        AddMissingColumns(connection, "CombatMatches", new Dictionary<string, string>
        {
            ["XpA"] = "INTEGER NOT NULL DEFAULT 0", ["XpB"] = "INTEGER NOT NULL DEFAULT 0",
            ["LevelUpA"] = "INTEGER NOT NULL DEFAULT 0", ["LevelUpB"] = "INTEGER NOT NULL DEFAULT 0",
            ["DropsA"] = "TEXT NOT NULL DEFAULT ''", ["DropsB"] = "TEXT NOT NULL DEFAULT ''",
            ["MasteryXpA"] = "INTEGER NOT NULL DEFAULT 0", ["MasteryXpB"] = "INTEGER NOT NULL DEFAULT 0",
            ["MasteryLevelUpA"] = "INTEGER NOT NULL DEFAULT 0", ["MasteryLevelUpB"] = "INTEGER NOT NULL DEFAULT 0"
        });
        AddMissingColumns(connection, "ForgeRecipes", new Dictionary<string, string> { ["Ingredients"] = "TEXT NOT NULL DEFAULT ''" });
        AddMissingColumns(connection, "FriendChallenges", new Dictionary<string, string> { ["InviteeId"] = "TEXT NULL" });
        AddMissingColumns(connection, "Items", new Dictionary<string, string>
        {
            ["Edge"] = "INTEGER NOT NULL DEFAULT 0",
            ["Pierce"] = "INTEGER NOT NULL DEFAULT 0",
            ["Insight"] = "INTEGER NOT NULL DEFAULT 0",
            ["Resolve"] = "INTEGER NOT NULL DEFAULT 0",
            ["Rarity"] = "TEXT NOT NULL DEFAULT ''",
            ["Image"] = "TEXT NOT NULL DEFAULT ''",
            ["Power"] = "INTEGER NOT NULL DEFAULT 0",
            ["Guard"] = "INTEGER NOT NULL DEFAULT 0",
            ["Vigor"] = "INTEGER NOT NULL DEFAULT 0",
            ["Focus"] = "INTEGER NOT NULL DEFAULT 0",
            ["Grit"] = "INTEGER NOT NULL DEFAULT 0"
        });
        AddMissingColumns(connection, "CombatMatches", new Dictionary<string, string>
        {
            ["ShadeDifficulty"] = "TEXT NULL",
            ["RuneA"] = "TEXT NULL",
            ["FormA"] = "TEXT NULL",
            ["RuneB"] = "TEXT NULL",
            ["FormB"] = "TEXT NULL",
            ["PointsDeltaA"] = "INTEGER NOT NULL DEFAULT 0",
            ["PointsDeltaB"] = "INTEGER NOT NULL DEFAULT 0",
            ["LeagueChangeA"] = "INTEGER NOT NULL DEFAULT 0",
            ["LeagueChangeB"] = "INTEGER NOT NULL DEFAULT 0",
            ["RatingDeltaA"] = "INTEGER NOT NULL DEFAULT 0",
            ["RatingDeltaB"] = "INTEGER NOT NULL DEFAULT 0",
            ["CoinsA"] = "INTEGER NOT NULL DEFAULT 0",
            ["CoinsB"] = "INTEGER NOT NULL DEFAULT 0",
            ["StatesA"] = "TEXT NOT NULL DEFAULT ''",
            ["StatesB"] = "TEXT NOT NULL DEFAULT ''",
            ["BonusesA"] = "TEXT NOT NULL DEFAULT ''",
            ["BonusesB"] = "TEXT NOT NULL DEFAULT ''",
            ["LastSeenA"] = "TEXT NULL",
            ["LastSeenB"] = "TEXT NULL",
            ["IsDraw"] = "INTEGER NOT NULL DEFAULT 0",
            ["PendingD8AdjustmentA"] = "INTEGER NOT NULL DEFAULT 0",
            ["PendingD8AdjustmentB"] = "INTEGER NOT NULL DEFAULT 0",
            ["UsedRunesA"] = "TEXT NOT NULL DEFAULT ''",
            ["UsedRunesB"] = "TEXT NOT NULL DEFAULT ''",
            ["PendingRerollA"] = "INTEGER NOT NULL DEFAULT 0",
            ["PendingRerollB"] = "INTEGER NOT NULL DEFAULT 0",
            ["PendingFormA"] = "TEXT NULL",
            ["PendingFormB"] = "TEXT NULL",
            ["TurnStartedUtc"] = "TEXT NULL",
            ["MissedTurnsA"] = "INTEGER NOT NULL DEFAULT 0",
            ["MissedTurnsB"] = "INTEGER NOT NULL DEFAULT 0",
            ["BanDeadlineUtc"] = "TEXT NULL",
            ["BannedRuneA"] = "TEXT NULL",
            ["BannedRuneB"] = "TEXT NULL",
            ["AcceptedA"] = "INTEGER NOT NULL DEFAULT 0",
            ["AcceptedB"] = "INTEGER NOT NULL DEFAULT 0",
            ["AcceptDeadlineUtc"] = "TEXT NULL",
            ["Mode"] = "TEXT NOT NULL DEFAULT 'ranked'",
            ["RematchA"] = "INTEGER NOT NULL DEFAULT 0",
            ["RematchB"] = "INTEGER NOT NULL DEFAULT 0",
            ["RematchMatchId"] = "TEXT NULL",
            ["TalismanA"] = "TEXT NULL",
            ["TalismanB"] = "TEXT NULL",
            ["TalismanUsesA"] = "INTEGER NOT NULL DEFAULT 0",
            ["TalismanUsesB"] = "INTEGER NOT NULL DEFAULT 0",
            ["TalismanFlagsA"] = "TEXT NOT NULL DEFAULT ''",
            ["TalismanFlagsB"] = "TEXT NOT NULL DEFAULT ''",
            ["TalismanFiredA"] = "TEXT NULL",
            ["TalismanFiredB"] = "TEXT NULL"
        });
        AddMissingColumns(connection, "CombatRounds", new Dictionary<string, string>
        {
            ["ShieldA"] = "INTEGER NULL", ["ShieldB"] = "INTEGER NULL",
            ["ManaA"] = "INTEGER NULL", ["ManaB"] = "INTEGER NULL",
            ["DamageToA"] = "INTEGER NULL", ["DamageToB"] = "INTEGER NULL",
            ["TalismanFiredA"] = "TEXT NULL", ["TalismanFiredB"] = "TEXT NULL",
            ["RerolledA"] = "INTEGER NOT NULL DEFAULT 0", ["RerolledB"] = "INTEGER NOT NULL DEFAULT 0",
            ["PickedFormA"] = "INTEGER NOT NULL DEFAULT 0", ["PickedFormB"] = "INTEGER NOT NULL DEFAULT 0",
            ["ShiftA"] = "INTEGER NOT NULL DEFAULT 0", ["ShiftB"] = "INTEGER NOT NULL DEFAULT 0"
        });
        AddMissingColumns(connection, "CombatMatches", new Dictionary<string, string>
        {
            ["TrialKey"] = "TEXT NULL",
            ["EffectsA"] = "TEXT NOT NULL DEFAULT ''", ["EffectsB"] = "TEXT NOT NULL DEFAULT ''"
        });
        AddMissingColumns(connection, "CombatRounds", new Dictionary<string, string> { ["EffectsA"] = "TEXT NULL", ["EffectsB"] = "TEXT NULL" });
        AddMissingColumns(connection, "Talismans", new Dictionary<string, string>
        {
            ["Rule"] = "TEXT NULL", ["Charges"] = "INTEGER NULL", ["ManaCost"] = "INTEGER NULL", ["HpCost"] = "INTEGER NULL",
            ["StartHp"] = "INTEGER NULL", ["StartManaChange"] = "INTEGER NULL"
        });
        AddMissingColumns(connection, "PlayerSettings", new Dictionary<string, string>
        {
            ["NoTurnPush"] = "INTEGER NOT NULL DEFAULT 0", ["NoMatchPush"] = "INTEGER NOT NULL DEFAULT 0",
            ["NoChallengePush"] = "INTEGER NOT NULL DEFAULT 0", ["NoTimerPush"] = "INTEGER NOT NULL DEFAULT 0"
        });
        AddMissingColumns(connection, "MatchQueue", new Dictionary<string, string>
        {
            ["LastHeartbeatUtc"] = "TEXT NULL",
            ["Mode"] = "TEXT NOT NULL DEFAULT 'ranked'"
        });
    }

    public static void AddMissingColumns(System.Data.Common.DbConnection connection, string table, Dictionary<string, string> columns)
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var info = connection.CreateCommand())
        {
            info.CommandText = $"PRAGMA table_info('{table}')";
            using var reader = info.ExecuteReader();
            while (reader.Read())
                existing.Add(reader.GetString(1));
        }

        foreach (var (name, definition) in columns)
        {
            if (existing.Contains(name)) continue;
            using var alter = connection.CreateCommand();
            alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {name} {definition}";
            alter.ExecuteNonQuery();
        }
    }
}
