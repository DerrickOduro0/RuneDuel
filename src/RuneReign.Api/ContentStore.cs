using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;

namespace RuneReign.Api;

// Server-side switches that are not part of the league rules record. Loaded from GameSettings at start-up.
public sealed record ServerSettings(
    int AcceptWindowSeconds,
    int AcceptGraceSeconds,
    int AwayNoticeSeconds,
    int AwayClaimSeconds,
    string SeasonNumber,
    string SeasonTitle,
    int StartingCoins,
    int StartingGems,
    string WheelSummary,
    int AbandonedMatchMinutes,
    int WinCoins,
    int LossCoins,
    int TutorialCoins,
    int CasualWinCoins,
    int CasualLossCoins,
    int ChallengeMinutes,
    int RematchSeconds,
    int TurnSeconds,
    int MissedTurnsForfeit,
    int TurnSweepSeconds);

// Owns the game content tables: seeds them on first start and reads them back for the API.
public static class ContentStore
{
    private const string CasualTag = "PvP · No points";
    private const string CasualText = "Duel a real mage with nothing at stake. No league points or rating change, but you still earn coins and quest progress.";
    private const string FriendTag = "Private · No points";
    private const string TrialTag = "PvP · Weekly rules";
    // {TrialName} and {TrialRule} are filled with this week's trial when the content is read.
    private const string TrialText = "This week: {TrialName}. {TrialRule} No league points; pays like casual, with bonus coins for your first {TrialBonusWins} trial wins each week.";
    private const string FriendText = "Create a code and send it to a rival, or enter theirs. No points, rating or coins change hands.";

    public static GameRules ReadSeedRules(string path) =>
        JsonSerializer.Deserialize<GameRules>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
        ?? throw new InvalidOperationException("GameRules.json is invalid.");

    // Fills every content table that is still empty. Rows that already exist are never overwritten,
    // so anything edited directly in the database survives a restart.
    public static void Seed(RuneDbContext db, GameRules seed)
    {
        var settings = new (string Key, string Value, string Description)[]
        {
            ("WinPoints", seed.WinPoints.ToString(), "League points for a ranked win."),
            ("LossPoints", seed.LossPoints.ToString(), "League points for a ranked loss (negative)."),
            ("DoubleWinCount", seed.DoubleWinCount.ToString(), "The first N wins of a season earn double points."),
            ("ProtectedBracketMatches", seed.ProtectedBracketMatches.ToString(), "New players are matched together for this many matches."),
            ("DefaultSkillRating", seed.DefaultSkillRating.ToString(), "Starting hidden skill rating."),
            ("MinimumChampionMatches", seed.MinimumChampionMatches.ToString(), "Matches needed to be crowned champion when the Wheel turns."),
            ("PointsPerLeague", seed.PointsPerLeague.ToString(), "Points needed to climb one league."),
            ("InitialMatchmakingGap", seed.InitialMatchmakingGap.ToString(), "Starting skill gap allowed between opponents."),
            ("MaximumMatchmakingGap", seed.MaximumMatchmakingGap.ToString(), "Largest skill gap allowed between opponents."),
            ("MatchmakingGapExpansionSeconds", seed.MatchmakingGapExpansionSeconds.ToString(), "Seconds of waiting before the skill gap widens."),
            ("QueueTimeoutSeconds", seed.QueueTimeoutSeconds.ToString(), "A searching player with no heartbeat for this long leaves the queue."),
            ("ProtectedBracketMaxWaitSeconds", seed.ProtectedBracketMaxWaitSeconds.ToString(), "After this wait a new player may meet anyone."),
            ("AcceptWindowSeconds", "10", "Seconds both players have to press Enter Match."),
            ("AcceptGraceSeconds", "2", "Extra seconds the server allows for slow connections."),
            ("AwayNoticeSeconds", "15", "Seconds without contact before a player is shown as away."),
            ("AwayClaimSeconds", "60", "Seconds an opponent must be away before the other player can claim the win."),
            ("WinCoins", "60", "Coins for winning a ranked duel."),
            ("LossCoins", "20", "Coins for finishing a ranked duel you lost."),
            ("TutorialCoins", "150", "Coins for finishing the tutorial duel."),
            ("CasualWinCoins", "30", "Coins for winning a casual duel."),
            ("CasualLossCoins", "10", "Coins for finishing a casual duel you lost."),
            ("ChallengeMinutes", "10", "How long a friend challenge code stays open."),
            ("RematchSeconds", "120", "How long after a casual or friend duel either player can ask for a rematch."),
            ("TurnSeconds", "45", "Seconds each player has to declare a state in a PvP duel before one is picked at random. 0 turns the timer off."),
            ("MissedTurnsForfeit", "3", "Turns in a row a player can let the timer run out before they forfeit. 0 never forfeits."),
            ("TurnSweepSeconds", "2", "How often the server looks for PvP turns whose timer ran out and plays them, without waiting for a player to ask. 0 leaves it to the players' own checks."),
            ("AbandonedMatchMinutes", "20", "A duel neither player has looked at for this many minutes is closed with no result."),
            ("SeasonNumber", "I", "Season number shown in the header."),
            ("SeasonTitle", "The Awakening", "Season title shown in the header."),
            ("StartingCoins", "800", "Coins given to a new player."),
            ("StartingGems", "10", "Gems given to a new player."),
            ("WheelSummary", "The Wheel turns on the 1st of each month. The top 3 leagues fall 3 tiers; every other league falls 1.", "Shown on the Ranks screen.")
        };
        var existingKeys = db.GameSettings.Select(x => x.Key).ToHashSet();
        foreach (var (key, value, description) in settings.Concat(Progression.SettingRows).Concat(TrialSupport.SettingRows).Concat(Mastery.SettingRows).Concat(CodexSettingRows).Concat(Moderation.SettingRows).Where(x => !existingKeys.Contains(x.Key)))
            db.GameSettings.Add(new GameSetting { Key = key, Value = value, Description = description });
        // Codex text the admin never edited follows the new rules: a row still holding an old default is replaced.
        var codexDefaults = CodexSettingRows.ToDictionary(x => x.Key, x => x.Value);
        foreach (var row in db.GameSettings.Where(x => x.Key.StartsWith("Codex.")).ToList())
            if (OldCodexDefaults.Contains(row.Value) && codexDefaults.TryGetValue(row.Key, out var fresh)) row.Value = fresh;
        // Form text comes from the combat engine, so it always matches what the form does.
        foreach (var form in db.SpellForms.ToList())
            form.Blurb = SpellBook.DescribeForm(form.Name);

        if (!db.GameClasses.Any())
        {
            var order = 0;
            foreach (var item in seed.Classes)
            {
                db.GameClasses.Add(new GameClass { Name = item.Name, Playstyle = item.Playstyle, CoreRule = item.CoreRule, SortOrder = order++ });
                var face = 0;
                foreach (var rune in item.Runes)
                    db.ClassRunes.Add(new ClassRune { ClassName = item.Name, Name = rune.Name, Meaning = rune.Meaning, Symbol = rune.Symbol, SortOrder = face++ });
            }
        }

        if (!db.LeagueTiers.Any())
            foreach (var league in seed.Leagues)
                db.LeagueTiers.Add(new LeagueTier { Number = league.Number, Name = league.Name });

        if (!db.SpellForms.Any())
        {
            var face = 0;
            foreach (var form in CombatEngine.GetForms())
                db.SpellForms.Add(new SpellForm { Name = form, Face = face++, State = CombatEngine.GetFormState(form), Blurb = SpellBook.DescribeForm(form) });
        }

        if (!db.CombatStates.Any())
        {
            db.CombatStates.AddRange(
                new CombatStateInfo { Name = "Break", Beats = "Flow", LosesTo = "Bind", SortOrder = 0 },
                new CombatStateInfo { Name = "Flow", Beats = "Bind", LosesTo = "Break", SortOrder = 1 },
                new CombatStateInfo { Name = "Bind", Beats = "Break", LosesTo = "Flow", SortOrder = 2 });
        }

        if (!db.GameTips.Any())
        {
            var tips = new[]
            {
                "Break beats Flow, Flow beats Bind, Bind beats Break. Declare your state in secret.",
                "Spend {FormPickCost} mana before a roll to choose the D8 yourself. Then only the rune die is rolled.",
                "Mana grows by 1 each turn, up to {ManaCap}. Save it for the turn that matters.",
                "Win the state clash with a matching form and you gain +2 damage; the losing side loses 1.",
                "Gravebound mages grow stronger below half health. Do not count them out.",
                "Frostwardens keep unspent shield between turns, up to 8.",
                "Every rune and form makes a named spell. Kenaz + Bolt is a Fireball; Laguz + Echo chills now and freezes next round.",
                "Curse makes a rune's effect stronger: Burn 3 instead of 2, Mark 4 instead of 3, a Hex that lasts two spells."
            };
            for (var i = 0; i < tips.Length; i++)
                db.GameTips.Add(new GameTip { Text = tips[i], SortOrder = i });
        }

        if (!db.ArenaModes.Any())
        {
            db.ArenaModes.AddRange(
                new ArenaMode { Key = "ranked", Title = "Ranked Duel", Tag = "PvP · League points", Icon = "swords", IsLive = true, SortOrder = 0, Description = "Face a mage of similar skill. Win +{WinPoints} points, lose −{LossPointsAbs}. The first {DoubleWinCount} wins of a season count double." },
                new ArenaMode { Key = "casual", Title = "Casual Duel", Tag = CasualTag, Icon = "helmet", IsLive = true, SortOrder = 1, Description = CasualText },
                new ArenaMode { Key = "shade", Title = "Duel the Shade", Tag = "Practice · No points", Icon = "book", IsLive = true, SortOrder = 2, Description = "Practise against a computer mage. Easy plays at random; Hard reads your habits and spends its mana. Nothing in your league or quests changes." },
                new ArenaMode { Key = "friend", Title = "Friend Challenge", Tag = FriendTag, Icon = "friends", IsLive = true, SortOrder = 3, Description = FriendText });
        }

        // Attributes are added by key, so new ones reach databases seeded before they existed.
        var attributes = new[]
        {
            new AttributeDefinition { Key = "power", Name = "Power", Icon = "⚔", Effect = "+1 damage on every attack", Cap = 2, SortOrder = 0 },
            new AttributeDefinition { Key = "guard", Name = "Guard", Icon = "⛨", Effect = "+1 shield whenever you raise one", Cap = 2, SortOrder = 1 },
            new AttributeDefinition { Key = "vigor", Name = "Vigor", Icon = "✚", Effect = "+1 healing whenever you heal", Cap = 2, SortOrder = 2 },
            new AttributeDefinition { Key = "focus", Name = "Focus", Icon = "◈", Effect = "+1 mana at the start of a duel", Cap = 1, SortOrder = 3 },
            new AttributeDefinition { Key = "grit", Name = "Grit", Icon = "▲", Effect = "−1 recoil damage from your own spells", Cap = 2, SortOrder = 4 },
            new AttributeDefinition { Key = "edge", Name = "Edge", Icon = "✦", Effect = "+1 damage when you win the clash", Cap = 2, SortOrder = 5 },
            new AttributeDefinition { Key = "pierce", Name = "Pierce", Icon = "➶", Effect = "Your attacks ignore 1 enemy shield", Cap = 2, SortOrder = 6 },
            new AttributeDefinition { Key = "insight", Name = "Insight", Icon = "◉", Effect = "Rerolling your rune costs 1 less", Cap = 1, SortOrder = 7 },
            new AttributeDefinition { Key = "resolve", Name = "Resolve", Icon = "❂", Effect = "−1 damage taken when you lose the clash", Cap = 1, SortOrder = 8 }
        };
        var existingAttributes = db.Attributes.Select(x => x.Key).ToHashSet();
        foreach (var attribute in attributes.Where(x => !existingAttributes.Contains(x.Key)))
            db.Attributes.Add(attribute);

        if (!db.EquipmentSlots.Any())
        {
            db.EquipmentSlots.AddRange(
                new EquipmentSlot { Key = "helmet", Name = "Helmet", SortOrder = 0 },
                new EquipmentSlot { Key = "armor", Name = "Armor", SortOrder = 1 },
                new EquipmentSlot { Key = "mantle", Name = "Cloak", SortOrder = 2 },
                new EquipmentSlot { Key = "sigil", Name = "Sigil", SortOrder = 3 },
                new EquipmentSlot { Key = "ring", Name = "Ring", SortOrder = 4 },
                new EquipmentSlot { Key = "charm", Name = "Charm", SortOrder = 5 },
                new EquipmentSlot { Key = "frame", Name = "Dice frame", SortOrder = 6 });
        }

        // Draft came after the other modes; add it to databases seeded before it existed.
        if (db.ArenaModes.Find("draft") is null)
            db.ArenaModes.Add(new ArenaMode { Key = "draft", Title = "Draft Duel", Tag = "PvP · Bans · No points", Icon = "scroll", IsLive = true, SortOrder = 4, Description = "Before the first roll, each mage bans one rune from the other's die for the whole duel. No league points or rating change; pays like a casual duel." });
        // The Weekly Rune Trial arrived after the other modes; add it to databases seeded before it existed.
        if (db.ArenaModes.Find(TrialSupport.ArenaKey) is null)
            db.ArenaModes.Add(new ArenaMode { Key = TrialSupport.ArenaKey, Title = "Rune Trial", Tag = TrialTag, Icon = "rune", IsLive = true, SortOrder = 2, Description = TrialText });

        // Casual and Friend Challenge used to be placeholders; open them in older databases.
        foreach (var (key, tag, text) in new[] { ("casual", CasualTag, CasualText), ("friend", FriendTag, FriendText) })
        {
            var mode = db.ArenaModes.Find(key);
            if (mode is not null && !mode.IsLive && mode.Tag == "Coming soon")
            {
                mode.IsLive = true; mode.Tag = tag; mode.Description = text;
            }
        }

        // The Tower replaced the Shade Gauntlet: its tile takes the Gauntlet's place on the battle screen.
        var gauntletMode = db.ArenaModes.Find("gauntlet");
        if (gauntletMode is not null) db.ArenaModes.Remove(gauntletMode);
        if (db.ArenaModes.Find(TowerMode.Key) is null && db.ArenaModes.Local.All(x => x.Key != TowerMode.Key))
            db.ArenaModes.Add(TowerMode);
        TowerEndpoints.Seed(db);

        // Duel the Shade used to be a placeholder; open it in databases seeded before it existed.
        var shadeMode = db.ArenaModes.Find("shade");
        if (shadeMode is not null && !shadeMode.IsLive && shadeMode.Tag == "Coming soon")
        {
            shadeMode.IsLive = true;
            shadeMode.Tag = "Practice · No points";
            shadeMode.Description = "Practise against a computer mage. Easy plays at random; Hard reads your habits and spends its mana. Nothing in your league or quests changes.";
        }

        // Items are added by key, so new gear appears in existing databases without touching edited rows.
        var items = new[]
        {
            new ItemDefinition { Key = "runebound-mantle", Name = "Runebound mantle", Kind = "mantle", Icon = "✦", Description = "The plain mantle every apprentice is given.", IsStarter = true, SortOrder = 0 },
            new ItemDefinition { Key = "frost-sigil", Name = "Frost sigil", Kind = "sigil", Icon = "❄", Description = "A cold seal worn at the collar.", IsStarter = true, SortOrder = 1 },
            new ItemDefinition { Key = "apprentice-charm", Name = "Apprentice's charm", Kind = "charm", Icon = "✧", Description = "A small token for luck in your first duels.", IsStarter = true, SortOrder = 2 },
            new ItemDefinition { Key = "apprentice-hood", Name = "Apprentice hood", Kind = "helmet", Icon = "♜", Description = "A simple cloth hood.", IsStarter = true, SortOrder = 3 },
            new ItemDefinition { Key = "padded-robe", Name = "Padded robe", Kind = "armor", Icon = "▣", Description = "Quilted cloth that stops very little.", IsStarter = true, SortOrder = 4 },
            new ItemDefinition { Key = "iron-circlet", Name = "Iron circlet", Kind = "helmet", Icon = "♜", Description = "A plain band of iron that steadies your wards.", PriceCoins = 400, InShop = true, Guard = 1, SortOrder = 10 },
            new ItemDefinition { Key = "seers-hood", Name = "Seer's hood", Kind = "helmet", Icon = "♜", Description = "Woven with threads that hum with mana.", PriceCoins = 900, InShop = true, Focus = 1, Rarity = "rare", SortOrder = 11 },
            new ItemDefinition { Key = "leather-jerkin", Name = "Leather jerkin", Kind = "armor", Icon = "▣", Description = "Thick hide that takes the sting out of recoil.", PriceCoins = 350, InShop = true, Grit = 1, SortOrder = 12 },
            new ItemDefinition { Key = "runeplate-vest", Name = "Runeplate vest", Kind = "armor", Icon = "▣", Description = "Plates etched with Algiz.", PriceCoins = 1100, InShop = true, Guard = 1, Grit = 1, Rarity = "rare", SortOrder = 13 },
            new ItemDefinition { Key = "ember-ring", Name = "Ring of embers", Kind = "ring", Icon = "◎", Description = "Warm to the touch. Your spells bite harder.", PriceCoins = 600, InShop = true, Power = 1, SortOrder = 14 },
            new ItemDefinition { Key = "duelist-ring", Name = "Duelist's ring", Kind = "ring", Icon = "◎", Description = "Worn by arena veterans.", PriceCoins = 1500, InShop = true, Power = 1, Vigor = 1, Rarity = "rare", SortOrder = 15 },
            new ItemDefinition { Key = "bloodstone-sigil", Name = "Bloodstone sigil", Kind = "sigil", Icon = "❖", Description = "A red stone that quickens healing.", PriceCoins = 500, InShop = true, Vigor = 1, SortOrder = 16 },
            new ItemDefinition { Key = "stormglass-sigil", Name = "Stormglass sigil", Kind = "sigil", Icon = "❖", Description = "Lightning trapped in glass.", PriceCoins = 1300, InShop = true, Power = 1, Rarity = "rare", SortOrder = 17 },
            new ItemDefinition { Key = "keen-circlet", Name = "Keen-edged circlet", Kind = "helmet", Icon = "♜", Description = "Sharpens the moment you read your rival right.", PriceCoins = 900, InShop = true, Edge = 1, Rarity = "rare", SortOrder = 30 },
            new ItemDefinition { Key = "crown-of-duels", Name = "Crown of Duels", Kind = "helmet", Icon = "♛", Description = "Worn by champions of the Wheel.", PriceCoins = 3200, InShop = true, Edge = 1, Focus = 1, Guard = 1, Rarity = "epic", SortOrder = 31 },
            new ItemDefinition { Key = "shadowmail", Name = "Shadowmail", Kind = "armor", Icon = "▣", Description = "Dark links that turn a lost clash into a glancing blow.", PriceCoins = 2400, InShop = true, Resolve = 1, Guard = 1, Rarity = "epic", SortOrder = 32 },
            new ItemDefinition { Key = "wanderers-cloak", Name = "Wanderer's cloak", Kind = "mantle", Icon = "☾", Description = "Patched many times, never torn through.", PriceCoins = 900, InShop = true, Resolve = 1, Rarity = "rare", SortOrder = 33 },
            new ItemDefinition { Key = "stormcaller-mantle", Name = "Stormcaller mantle", Kind = "mantle", Icon = "☾", Description = "Crackles when you raise your staff.", PriceCoins = 2800, InShop = true, Pierce = 1, Power = 1, Rarity = "epic", SortOrder = 34 },
            new ItemDefinition { Key = "piercing-sigil", Name = "Piercing sigil", Kind = "sigil", Icon = "❖", Description = "A needle-thin rune that finds the gap in any ward.", PriceCoins = 1000, InShop = true, Pierce = 1, Rarity = "rare", SortOrder = 35 },
            new ItemDefinition { Key = "seer-ring", Name = "Ring of the Seer", Kind = "ring", Icon = "◎", Description = "Lets you see a better rune before you need it.", PriceCoins = 1100, InShop = true, Insight = 1, Rarity = "rare", SortOrder = 36 },
            new ItemDefinition { Key = "bladeweaver-ring", Name = "Bladeweaver ring", Kind = "ring", Icon = "◎", Description = "Two thin bands that cut as one.", PriceCoins = 2600, InShop = true, Edge = 1, Power = 1, Rarity = "epic", SortOrder = 37 },
            new ItemDefinition { Key = "thornspike-charm", Name = "Thornspike charm", Kind = "charm", Icon = "✧", Description = "Barbed, and so are your spells.", PriceCoins = 1200, InShop = true, Pierce = 1, Grit = 1, Rarity = "rare", SortOrder = 38 },
            new ItemDefinition { Key = "warding-charm", Name = "Warding charm", Kind = "charm", Icon = "✧", Description = "A knot charm against harm.", PriceCoins = 700, InShop = true, Guard = 1, SortOrder = 18 },
            new ItemDefinition { Key = "moonlit-cloak", Name = "Moonlit cloak", Kind = "mantle", Icon = "☾", Description = "A deep blue cloak that catches the light. Cosmetic.", PriceCoins = 750, InShop = true, Rarity = "rare", SortOrder = 20 },
            new ItemDefinition { Key = "aether-lantern", Name = "Aether lantern", Kind = "charm", Icon = "◈", Description = "A lantern that burns without oil. Cosmetic.", PriceCoins = 1200, InShop = true, Rarity = "rare", SortOrder = 21 },
            new ItemDefinition { Key = "ruby-rune-frame", Name = "Ruby rune frame", Kind = "frame", Icon = "◆", Description = "A red frame for your rune dice. Cosmetic.", PriceGems = 50, InShop = true, Rarity = "epic", SortOrder = 22 }
        };
        var existingItems = db.Items.Select(x => x.Key).ToHashSet();
        foreach (var item in items.Where(x => !existingItems.Contains(x.Key)))
            db.Items.Add(item);
        // Items stored before rarity existed get theirs from the list above.
        var rarityByKey = items.ToDictionary(x => x.Key, x => x.Rarity);
        foreach (var stored in db.Items.Where(x => x.Rarity == "" || x.Rarity == null).ToList())
            stored.Rarity = rarityByKey.GetValueOrDefault(stored.Key, "common");

        // Starter talismans. Behaviour lives in RuneReign.Domain.Talismans; this is the shop text and price.
        var talismans = new[]
        {
            new TalismanDefinition { Key = Talismans.LuckyKnot, Name = "Lucky Knot", Icon = "ᛃ", Effect = "Your first reroll each duel is free.", Drawback = "", Budget = 2, PriceCoins = 400, SortOrder = 0 },
            new TalismanDefinition { Key = Talismans.MirrorShard, Name = "Mirror Shard", Icon = "ᛞ", Effect = "Once per duel, flip your D8 to its opposite face (Bolt \u2194 Nova, Wave \u2194 Echo, Ward \u2194 Surge, Drain \u2194 Curse).", Drawback = "Costs 1 mana.", Budget = 3, PriceCoins = 500, SortOrder = 1 },
            new TalismanDefinition { Key = Talismans.EmberCoal, Name = "Ember Coal", Icon = "ᚲ", Effect = "Every time you lose a clash, gain 1 mana.", Drawback = "Start the duel with 1 less mana.", Budget = 3, PriceCoins = 450, SortOrder = 2 },
            new TalismanDefinition { Key = Talismans.IronSeal, Name = "Iron Seal", Icon = "ᛉ", Effect = "The first time you lose a clash, the winner gets no +2 bonus.", Drawback = "Start the duel at 28 HP.", Budget = 3, PriceCoins = 550, SortOrder = 3 },
            new TalismanDefinition { Key = Talismans.GamblersCoin, Name = "Gambler's Coin", Icon = "ᛈ", Effect = "Twice per duel, reroll your D6 and D8 together.", Drawback = "Costs 1 HP each time.", Budget = 3, PriceCoins = 500, SortOrder = 4 },
            new TalismanDefinition { Key = Talismans.PatientStone, Name = "Patient Stone", Icon = "ᛁ", Effect = "Twice per duel, gain 1 mana now.", Drawback = "No reroll, pick or shift that turn.", Budget = 3, PriceCoins = 400, SortOrder = 5 },
            new TalismanDefinition { Key = Talismans.SecondWind, Name = "Second Wind", Icon = "ᛒ", Effect = "The first time your HP drops to 10 or less, gain 1 mana and your next reroll is free.", Drawback = "", Budget = 3, PriceCoins = 450, SortOrder = 6 },
            new TalismanDefinition { Key = Talismans.TwinMark, Name = "Twin Mark", Icon = "ᛗ", Effect = "Once per duel, any state you declare this turn earns the +2 clash bonus.", Drawback = "Costs 2 mana.", Budget = 3, PriceCoins = 600, SortOrder = 7 }
        };
        // The talisman slip draws its icon. The original symbols were never shown, so they become each talisman's rune.
        var runeIcons = new Dictionary<string, (string Old, string Rune)>
        {
            [Talismans.LuckyKnot] = ("\u221e", "ᛃ"), [Talismans.MirrorShard] = ("\u25c8", "ᛞ"), [Talismans.EmberCoal] = ("\u2668", "ᚲ"),
            [Talismans.IronSeal] = ("\u26e8", "ᛉ"), [Talismans.GamblersCoin] = ("\u25ce", "ᛈ"), [Talismans.PatientStone] = ("\u25c9", "ᛁ"),
            [Talismans.SecondWind] = ("\u2740", "ᛒ"), [Talismans.TwinMark] = ("\u264a", "ᛗ")
        };
        foreach (var t in db.Talismans.ToList())
            if (runeIcons.TryGetValue(t.Key, out var icon) && t.Icon == icon.Old) t.Icon = icon.Rune;
        var existingTalismans = db.Talismans.Select(x => x.Key).ToHashSet();
        foreach (var talisman in talismans.Where(x => !existingTalismans.Contains(x.Key)))
            db.Talismans.Add(talisman);

        // Objectives are added by key, so new ones reach servers that already have the first set.
        {
            var objectives = new[]
            {
                new Objective { Key = "first-steps", Kind = "quest", Name = "First steps", Task = "Play 1 ranked match", Metric = "season_matches", Target = 1, Repeat = "season", RewardCoins = 50, SortOrder = 0 },
                new Objective { Key = "first-victory", Kind = "quest", Name = "First victory", Task = "Win 1 ranked match", Metric = "season_wins", Target = 1, Repeat = "season", RewardCoins = 75, SortOrder = 1 },
                new Objective { Key = "arena-regular", Kind = "quest", Name = "Arena regular", Task = "Complete 3 ranked matches", Metric = "season_matches", Target = 3, Repeat = "season", RewardCoins = 100, SortOrder = 2 },
                new Objective { Key = "rising-mage", Kind = "quest", Name = "Rising mage", Task = "Win 5 ranked matches", Metric = "season_wins", Target = 5, Repeat = "season", RewardCoins = 250, RewardGems = 5, SortOrder = 3 },
                new Objective { Key = "daily-duel", Kind = "mission", Name = "Daily duel", Task = "Finish 1 match today", Metric = "matches_today", Target = 1, Repeat = "daily", RewardCoins = 30, SortOrder = 10 },
                new Objective { Key = "daily-win", Kind = "mission", Name = "Daily victory", Task = "Win 1 match today", Metric = "wins_today", Target = 1, Repeat = "daily", RewardCoins = 60, SortOrder = 11 },
                new Objective { Key = "daily-trio", Kind = "mission", Name = "Three duels", Task = "Finish 3 matches today", Metric = "matches_today", Target = 3, Repeat = "daily", RewardCoins = 90, SortOrder = 12 },
                new Objective { Key = "daily-login", Kind = "reward", Name = "Daily login", Task = "Visit the realm today", Metric = "login", Target = 1, Repeat = "daily", RewardCoins = 25, SortOrder = 20 },
                new Objective { Key = "season-milestone", Kind = "reward", Name = "Season milestone", Task = "Complete 10 matches this season", Metric = "season_matches", Target = 10, Repeat = "season", RewardGems = 10, SortOrder = 21 },
                new Objective { Key = "league-promotion", Kind = "reward", Name = "League promotion", Task = "Climb out of the Apprentice league", Metric = "promotions", Target = 1, Repeat = "once", RewardCoins = 200, SortOrder = 22 },
                // Season quests beyond ranked play.
                new Objective { Key = "gauntlet-climber", Kind = "quest", Name = TowerQuests[0].Name, Task = TowerQuests[0].Task, Metric = TowerQuests[0].Metric, Target = TowerQuests[0].Target, Repeat = "season", RewardCoins = 150, SortOrder = 4 },
                new Objective { Key = "friendly-rivals", Kind = "quest", Name = "Friendly rivals", Task = "Finish 3 friend duels", Metric = "friend_duels_season", Target = 3, Repeat = "season", RewardCoins = 120, SortOrder = 5 },
                new Objective { Key = "arena-veteran", Kind = "quest", Name = "Arena veteran", Task = "Win 15 ranked matches", Metric = "season_wins", Target = 15, Repeat = "season", RewardCoins = 400, RewardGems = 10, SortOrder = 6 },
                // Daily missions.
                new Objective { Key = "daily-shade", Kind = "mission", Name = "Shade sparring", Task = "Fight the Shade twice today (practice or Tower)", Metric = "shade_duels_today", Target = 2, Repeat = "daily", RewardCoins = 40, SortOrder = 13 },
                new Objective { Key = "daily-gauntlet", Kind = "mission", Name = TowerQuests[1].Name, Task = TowerQuests[1].Task, Metric = TowerQuests[1].Metric, Target = TowerQuests[1].Target, Repeat = "daily", RewardCoins = 60, SortOrder = 14 },
                // Rewards: milestones and the daily sweep.
                new Objective { Key = "daily-sweep", Kind = "reward", Name = "Daily sweep", Task = "Claim 3 daily missions today", Metric = "missions_claimed_today", Target = 3, Repeat = "daily", RewardGems = 3, SortOrder = 23 },
                new Objective { Key = "hot-streak", Kind = "reward", Name = "Hot streak", Task = "Win 3 duels in a row", Metric = "best_win_streak", Target = 3, Repeat = "once", RewardCoins = 200, RewardGems = 5, SortOrder = 24 },
                new Objective { Key = "crown-breaker", Kind = "reward", Name = TowerQuests[2].Name, Task = TowerQuests[2].Task, Metric = TowerQuests[2].Metric, Target = TowerQuests[2].Target, Repeat = "once", RewardCoins = 500, RewardGems = 15, SortOrder = 25 },
                new Objective { Key = "collector", Kind = "reward", Name = "Collector", Task = "Own 10 pieces of gear", Metric = "items_owned", Target = 10, Repeat = "once", RewardCoins = 150, SortOrder = 26 },
                new Objective { Key = "talisman-keeper", Kind = "reward", Name = "Talisman keeper", Task = "Own 3 talismans", Metric = "talismans_owned", Target = 3, Repeat = "once", RewardGems = 5, SortOrder = 27 },
                new Objective { Key = "seasoned-mage", Kind = "reward", Name = "Seasoned mage", Task = "Reach level 5", Metric = "level", Target = 5, Repeat = "once", RewardCoins = 100, RewardGems = 5, SortOrder = 28 },
                new Objective { Key = "master-mage", Kind = "reward", Name = "Master mage", Task = "Reach level 10", Metric = "level", Target = 10, Repeat = "once", RewardCoins = 250, RewardGems = 10, SortOrder = 29 }
            };
            var existingObjectives = db.Objectives.Select(x => x.Key).ToHashSet();
            foreach (var objective in objectives.Where(x => !existingObjectives.Contains(x.Key)))
                db.Objectives.Add(objective);
            // The Gauntlet quests now count the Tower. Each is moved over once, while it still tracks a Gauntlet number;
            // the admin's own rewards and order are kept.
            foreach (var stored in db.Objectives.Where(x => x.Metric.StartsWith("gauntlet_")).ToList())
            {
                var tower = TowerQuests.FirstOrDefault(x => x.OldMetric == stored.Metric);
                if (tower.Metric is null) continue;
                stored.Metric = tower.Metric; stored.Target = tower.Target; stored.Name = tower.Name; stored.Task = tower.Task;
            }
            var shadeSparring = db.Objectives.Find("daily-shade");
            if (shadeSparring is not null && shadeSparring.Task == "Fight the Shade twice today (practice or Gauntlet)")
                shadeSparring.Task = "Fight the Shade twice today (practice or Tower)";
        }

        if (!db.StoryChapters.Any())
        {
            db.StoryChapters.AddRange(
                new StoryChapterDefinition { Number = 1, Title = "The first rune", UnlockMatches = 0, Body = "The old gates have opened. Every mage who enters the arena carries six runes and a single die of forms. Win your first duels to learn what the runes remember." },
                new StoryChapterDefinition { Number = 2, Title = "Ash and ice", UnlockMatches = 5, Body = "The Flamecallers and the Frostwardens fought the first war of the runes. Neither side won, and the arena was built on the ashes so the quarrel could be settled one duel at a time." },
                new StoryChapterDefinition { Number = 3, Title = "The Wheel", UnlockMatches = 15, Body = "No crown lasts. Each month the Wheel turns and every mage falls back down the ladder. Only the Hall of Fame remembers who stood at the top." });
        }

        db.SaveChanges();
    }

    // The codex: the rules reference players can open at any time. Titles are headings; the text is stored
    // as game settings (keys starting "Codex.") so the admin can edit it. {Name} tokens are filled in.
    public static readonly (string Key, string Title, string Text)[] CodexSections =
    [
        ("Codex.Dice", "Reading your dice", "Each turn both mages roll two dice in the open. The rune die (D6) shows one of your class's six runes: its numbers (damage, shield or healing) and its effect, such as Burn or Chill. The form die (D8) sets how the spell is delivered, and its tag shows the state it wants. A rune you have played will not come up again until you have played all six."),
        ("Codex.Spells", "Spells", "A rune and a form together make a spell, and every one of the 192 pairs has its own name: Kenaz + Bolt is a Fireball, Isa + Nova a Blizzard, Ingwaz + Echo a Second Sowing. The rune decides the effect and the form decides the delivery, so the same rune plays very differently on different faces. Look up any rune to see its eight spells."),
        ("Codex.Effects", "Effects", "Rune effects outlast the round. They show as badges on each mage's plate; tap a badge to read it. Effects tick at the end of the round: Burn and Regen deal or heal their number and drop by 1, a Seed planted last round bursts, and Chill, Freeze, Hex and Wither wear off. Berkano cleanses them all."),
        ("Codex.Triangle", "The triangle", "Once the dice are shaped, both mages secretly declare Break, Flow or Bind. Break beats Flow, Flow beats Bind, Bind beats Break. The losing spell deals 1 less damage. If the winner declared the state their form wants, they gain +2 damage and +2 shield, and a winning Bind also deals 2 recoil to the loser. Declare the same state and there is no clash: both spells land as rolled."),
        ("Codex.Reading", "Reading your opponent", "Your opponent's dice are on the table too. The tag on their form shows the state it wants, and most mages chase their +2. Their last three states are shown under their dice. Declare the state that beats what they are likely to play, and remember they are reading you the same way."),
        ("Codex.Mana", "Mana and shaping", "You start a duel with {StartMana} mana and gain 1 after every round, up to {ManaCap}. Before you declare you may shape your dice: reroll your rune for {RerollManaCost} mana (once a turn, always a different rune) or choose your D8 face for {FormPickCost} mana. Your opponent sees everything you shape. Saving mana for the turn that matters is often the strongest play."),
        ("Codex.Health", "Health and shields", "Every mage starts with {MaxHp} health. Shields block damage before health and protect you in the same turn you raise them, up to {MaxShield}. Unused shield fades at the end of the turn, unless you are a Frostwarden. Wave goes straight through shields."),
        ("Codex.Talismans", "Talismans", "A talisman bends one rule. Equip one before a duel. Some trigger on their own; others have a Use button while you shape your dice and a few charges per duel. Most have a drawback. Your opponent can see your talisman, so play around theirs."),
        ("Codex.League", "Leagues", "Ranked duels move you through {LeagueCount} leagues, from {BottomLeague} up to {TopLeague}. A win earns {WinPoints} points and a loss costs {LossPointsAbs}. Your first {DoubleWinCount} wins each season count double. Every {PointsPerLeague} points takes you up a league, and dropping below 0 takes you down one. Your first {ProtectedBracketMatches} matches are against other new mages where possible."),
        ("Codex.Wheel", "The Wheel", "The Wheel turns at the start of each month. The highest mage with at least {MinimumChampionMatches} matches that season is crowned champion and enters the Hall of Fame. Then everyone falls: the top 3 leagues drop 3 tiers, every other league drops 1, and points start again from 0.")
    ];

    // How each class plays, shown in the codex and in the tutorial's class lesson. Keys are "Codex.Class.<Name>".
    public static readonly (string ClassName, string Text)[] CodexClassGuides =
    [
        ("Flamecaller", "Burn and burst. Kenaz and Nauthiz set the enemy Burning, Dagaz Ignites that Burn for a big hit, and Hagalaz shatters any shield. The biggest runes burn you too, and rerolls cost 1 HP instead of mana, so keep an eye on your health."),
        ("Frostwarden", "Chill and Freeze. Isa and Laguz Chill the enemy so their next spell hits for 2 less, and Laguz Freezes a mage who is already Chilled so they cannot shape their dice. Raise shield with Algiz, Othala or Ward and keep whatever you do not use, up to {MaxShield}; Uruz turns that stored shield into damage. Wave and Hagalaz go through it."),
        ("Fateweaver", "Control. Once a turn, shift your D8 one face up or down for free (not a face you chose with mana). Mannaz Marks the enemy for a bigger next hit, Ansuz Hexes their next rune, Gebo takes their mana, and Fehu and Perthro feed your own shaping."),
        ("Gravebound", "Comeback. Every round you lose 4 or more HP you gain a Soul (up to 5): Raidho hits harder with each one and Jera spends them all to heal. Last Stand: at {HalfHp} HP or less every damaging spell gets +2. Ingwaz plants Seeds that ignore shields, and Eihwaz cheats death once.")
    ];

    // Codex texts shipped before rune effects. A row still holding one of these was never edited, so it is updated.
    private static readonly HashSet<string> OldCodexDefaults =
    [
        "Each turn both mages roll two dice in the open. The rune die (D6) shows one of your class's six runes and sets the spell's strength: damage, shield or healing. The form die (D8) sets what the spell does, and its tag shows the state it wants. A rune you have played will not come up again until you have played all six.",
        "The hardest hitter, and its biggest runes burn you too. Rerolls cost 1 HP instead of mana, so you can reroll every turn and keep your mana for choosing your D8. Mind your health.",
        "Raise shields with Algiz, Othala or Ward and keep whatever you do not use, up to {MaxShield}. Build a wall early, then trade blows while it soaks up the damage. Wave ignores your shield, so watch for it.",
        "Once a turn, shift your D8 one face up or down for free. Use it to reach the form whose state you want to declare. A face you chose with mana cannot be shifted.",
        "Last Stand: at {HalfHp} HP or less, every spell gets +2 damage. Play safe early, take a few hits, then turn the duel around when it counts."
    ];

    public static IEnumerable<(string Key, string Value, string Description)> CodexSettingRows =>
        CodexSections.Select(x => (x.Key, x.Text, $"Codex: {x.Title}. Tokens such as {{ManaCap}} are filled in."))
            .Concat(CodexClassGuides.Select(x => ($"Codex.Class.{x.ClassName}", x.Text, $"Codex: how a {x.ClassName} plays. Also shown in the tutorial.")));

    public static Dictionary<string, string> ReadSettings(RuneDbContext db) =>
        db.GameSettings.AsNoTracking().ToDictionary(x => x.Key, x => x.Value);

    public static GameRules LoadRules(RuneDbContext db, GameRules seed)
    {
        var s = ReadSettings(db);
        int Get(string key, int fallback) => s.TryGetValue(key, out var raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;
        var classes = db.GameClasses.AsNoTracking().OrderBy(x => x.SortOrder).ToList();
        var runes = db.ClassRunes.AsNoTracking().OrderBy(x => x.SortOrder).ToList();
        var classDefinitions = classes
            .Select(c => new ClassDefinition(c.Name, c.Playstyle, c.CoreRule, runes.Where(r => r.ClassName == c.Name).Select(r => new RuneDefinition(r.Name, r.Meaning, r.Symbol)).ToList()))
            .ToList();
        var leagues = db.LeagueTiers.AsNoTracking().OrderBy(x => x.Number).Select(x => new LeagueDefinition(x.Number, x.Name)).ToList();
        return new GameRules(
            classDefinitions.Count > 0 ? classDefinitions : seed.Classes,
            leagues.Count > 0 ? leagues : seed.Leagues,
            Get("WinPoints", seed.WinPoints),
            Get("LossPoints", seed.LossPoints),
            Get("DoubleWinCount", seed.DoubleWinCount),
            Get("ProtectedBracketMatches", seed.ProtectedBracketMatches),
            Get("DefaultSkillRating", seed.DefaultSkillRating),
            Get("MinimumChampionMatches", seed.MinimumChampionMatches),
            Get("PointsPerLeague", seed.PointsPerLeague),
            Get("InitialMatchmakingGap", seed.InitialMatchmakingGap),
            Get("MaximumMatchmakingGap", seed.MaximumMatchmakingGap),
            Get("MatchmakingGapExpansionSeconds", seed.MatchmakingGapExpansionSeconds),
            Get("QueueTimeoutSeconds", seed.QueueTimeoutSeconds),
            Get("ProtectedBracketMaxWaitSeconds", seed.ProtectedBracketMaxWaitSeconds));
    }

    public static ServerSettings LoadServerSettings(RuneDbContext db)
    {
        var s = ReadSettings(db);
        int Get(string key, int fallback) => s.TryGetValue(key, out var raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;
        string Text(string key, string fallback) => s.TryGetValue(key, out var raw) && !string.IsNullOrWhiteSpace(raw) ? raw : fallback;
        return new ServerSettings(
            Get("AcceptWindowSeconds", 10),
            Get("AcceptGraceSeconds", 2),
            Get("AwayNoticeSeconds", 15),
            Get("AwayClaimSeconds", 60),
            Text("SeasonNumber", "I"),
            Text("SeasonTitle", "The Awakening"),
            Get("StartingCoins", 800),
            Get("StartingGems", 10),
            Text("WheelSummary", ""),
            Get("AbandonedMatchMinutes", 20),
            Get("WinCoins", 60),
            Get("LossCoins", 20),
            Get("TutorialCoins", 150),
            Get("CasualWinCoins", 30),
            Get("CasualLossCoins", 10),
            Get("ChallengeMinutes", 10),
            Get("RematchSeconds", 120),
            Math.Max(0, Get("TurnSeconds", 45)),
            Math.Max(0, Get("MissedTurnsForfeit", 3)),
            Math.Max(0, Get("TurnSweepSeconds", 2)));
    }

    // Values that content text can refer to as {Name}.
    public static Dictionary<string, string> Tokens(GameRules rules) => new()
    {
        ["WinPoints"] = rules.WinPoints.ToString(),
        ["LossPointsAbs"] = Math.Abs(rules.LossPoints).ToString(),
        ["DoubleWinCount"] = rules.DoubleWinCount.ToString(),
        ["ProtectedBracketMatches"] = rules.ProtectedBracketMatches.ToString(),
        ["MinimumChampionMatches"] = rules.MinimumChampionMatches.ToString(),
        ["FormPickCost"] = CombatEngine.FormPickCost.ToString(),
        ["ManaCap"] = CombatEngine.ManaCap.ToString(),
        ["StartMana"] = CombatEngine.StartMana.ToString(),
        ["RerollManaCost"] = CombatEngine.RerollManaCost.ToString(),
        ["PointsPerLeague"] = rules.PointsPerLeague.ToString(),
        ["LeagueCount"] = rules.Leagues.Count.ToString(),
        ["TopLeague"] = rules.Leagues.OrderBy(x => x.Number).FirstOrDefault()?.Name ?? "",
        ["BottomLeague"] = rules.Leagues.OrderBy(x => x.Number).LastOrDefault()?.Name ?? "",
        ["MaxHp"] = "30",
        ["HalfHp"] = "15",
        ["MaxShield"] = "8"
    };

    public static string Fill(string text, Dictionary<string, string> tokens)
    {
        foreach (var (key, value) in tokens)
            text = text.Replace("{" + key + "}", value);
        return text;
    }

    private static ArenaMode TowerMode => new()
    {
        Key = "tower", Title = "The Tower", Tag = "PvE climb · No points", Icon = "crown", IsLive = true, SortOrder = 4,
        Description = "Climb a hundred floors of ever harder Shades. Cleared floors stay cleared; retry any open floor as often as you like. Each floor pays coins and Forge materials the first time you clear it."
    };

    // The quests that used to count Gauntlet runs, and what they count in the Tower.
    private static readonly (string OldMetric, string Metric, int Target, string Name, string Task)[] TowerQuests =
    [
        ("gauntlet_best_season", "tower_wins_season", 5, "Tower climber", "Win 5 Tower floor duels this season"),
        ("gauntlet_floors_today", "tower_floors_today", 3, "Into the Tower", "Win 3 Tower floor duels today"),
        ("gauntlet_best_ever", "tower_highest", 8, "Crown breaker", "Clear floor 8 of the Tower, the Hollow Crown")
    ];

    public static async Task<object> BuildContent(RuneDbContext db, GameRules rules, ServerSettings server)
    {
        var tokens = Tokens(rules);
        var trial = TrialSupport.Current(DateTime.UtcNow);
        tokens["TrialName"] = trial.Name;
        tokens["TrialRule"] = trial.Rule;
        tokens["TrialBonusWins"] = TrialSupport.BonusWins.ToString();
        var forms = await db.SpellForms.AsNoTracking().OrderBy(x => x.Face).ToListAsync();
        var states = await db.CombatStates.AsNoTracking().OrderBy(x => x.SortOrder).ToListAsync();
        var tips = await db.GameTips.AsNoTracking().OrderBy(x => x.SortOrder).ToListAsync();
        var modes = await db.ArenaModes.AsNoTracking().OrderBy(x => x.SortOrder).ToListAsync();
        var codexText = await db.GameSettings.AsNoTracking().Where(x => x.Key.StartsWith("Codex.")).ToDictionaryAsync(x => x.Key, x => x.Value);
        string Codex(string key, string fallback) => Fill(codexText.TryGetValue(key, out var text) && !string.IsNullOrWhiteSpace(text) ? text : fallback, tokens);
        return new
        {
            season = new { number = server.SeasonNumber, title = server.SeasonTitle },
            classes = rules.Classes,
            leagues = rules.Leagues,
            forms = forms.Select(x => new { x.Name, x.Face, x.State, blurb = SpellBook.DescribeForm(x.Name) }),
            states = states.Select(x => new { x.Name, x.Beats, x.LosesTo }),
            tips = tips.Select(x => Fill(x.Text, tokens)),
            attributes = await db.Attributes.AsNoTracking().OrderBy(x => x.SortOrder).Select(x => new { x.Key, x.Name, x.Icon, x.Effect, x.Cap }).ToListAsync(),
            talismans = await db.Talismans.AsNoTracking().Where(x => x.Enabled).OrderBy(x => x.SortOrder).Select(x => new { x.Key, x.Name, x.Icon, x.Effect, x.Drawback, x.Rarity, x.PriceCoins, x.Ranked }).ToListAsync(),
            slots = await db.EquipmentSlots.AsNoTracking().OrderBy(x => x.SortOrder).Select(x => new { x.Key, x.Name }).ToListAsync(),
            arenaModes = modes.Select(x => new { x.Key, x.Title, x.Tag, description = Fill(x.Description, tokens), x.Icon, live = x.IsLive }),
            // This week's Rune Trial, for the Arena card and its rotation countdown.
            trial = TrialSupport.Dto(trial, DateTime.UtcNow),
            rules = new
            {
                rules.WinPoints,
                rules.LossPoints,
                rules.DoubleWinCount,
                rules.ProtectedBracketMatches,
                rules.MinimumChampionMatches,
                rules.PointsPerLeague,
                server.AcceptWindowSeconds,
                server.AwayNoticeSeconds,
                server.AwayClaimSeconds,
                server.TurnSeconds,
                server.MissedTurnsForfeit,
                wheelSummary = server.WheelSummary,
                maxHp = 30,
                CombatEngine.StartMana,
                CombatEngine.ManaCap,
                CombatEngine.FormPickCost,
                CombatEngine.RerollManaCost,
                maxShield = 8
            },
            // Everything the codex screen shows. Runes carry their class and their numbers from the combat engine.
            codex = new
            {
                sections = CodexSections.Select(x => new { key = x.Key[(x.Key.IndexOf('.') + 1)..].ToLowerInvariant(), x.Title, text = Codex(x.Key, x.Text) }),
                runes = rules.Classes.SelectMany(c => c.Runes.Select(r => new
                {
                    r.Name, r.Symbol, r.Meaning, className = c.Name, effect = CombatEngine.DescribeRune(r.Name),
                    // The rune's eight spells, in D8 order.
                    spells = CombatEngine.GetForms().Select(f => new { form = f, name = SpellBook.Name(r.Name, f), state = CombatEngine.GetFormState(f) })
                })),
                effects = MageEffects.Glossary.Select(x => new { x.Key, x.Name, x.Text }),
                classes = rules.Classes.Select(c => new
                {
                    c.Name,
                    c.Playstyle,
                    c.CoreRule,
                    guide = Codex($"Codex.Class.{c.Name}", CodexClassGuides.FirstOrDefault(g => g.ClassName == c.Name).Text ?? "")
                })
            },
            settingsDefaults = new PlayerSettingsDto(false, true, true, false)
        };
    }
}

public sealed record PlayerSettingsDto(bool ReduceMotion, bool DamageNumbers, bool DiceAnimation, bool CompactHud,
    bool PushTurn = true, bool PushMatchFound = true, bool PushChallenge = true, bool PushTimer = true);
