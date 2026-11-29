namespace RuneReign.Domain;

// Every rune + form pair is a named spell: 24 runes × 8 forms = 192 spells, each with its own name.
// Names are listed per rune in D8 order: Bolt, Wave, Ward, Drain, Curse, Surge, Echo, Nova.
public static class SpellBook
{
    private static readonly Dictionary<string, string[]> Names = new()
    {
        // Flamecaller
        ["Kenaz"] = ["Fireball", "Flame Tide", "Ember Wall", "Cinder Leech", "Smoldering Hex", "Kindling Rush", "Twin Flame", "Inferno"],
        ["Sowilo"] = ["Sunspear", "Solar Flare", "Sun Aegis", "Dawn's Kiss", "Blinding Glare", "Daybreak Surge", "Noon Echo", "Supernova"],
        ["Nauthiz"] = ["Spark Shot", "Ash Drift", "Hearth Guard", "Need-Fire Siphon", "Scorch Mark", "Fuel the Fire", "Ember Pulse", "Desperate Blaze"],
        ["Thurisaz"] = ["Thorn Lance", "Bramble Wave", "Briar Shield", "Bloodthorn", "Thorn Curse", "Thornrush", "Splinter Echo", "Giant's Wrath"],
        ["Hagalaz"] = ["Hailstone", "Hailstorm", "Hail Bulwark", "Shard Siphon", "Shatter Hex", "Storm Surge", "Rolling Thunder", "Cataclysm"],
        ["Dagaz"] = ["Dawnbreaker", "Wildfire", "Ash Ward", "Soul Pyre", "Ignition Hex", "Breakthrough", "Afterburn", "Meteor"],
        // Frostwarden
        ["Isa"] = ["Ice Shard", "Frost Wave", "Ice Wall", "Frostbite", "Chilling Hex", "Rime Rush", "Cold Echo", "Blizzard"],
        ["Algiz"] = ["Spiked Guard", "Guardian Tide", "Glacier Aegis", "Sanctuary Siphon", "Frostbound Oath", "Bulwark Surge", "Watchful Echo", "Aurora Shield"],
        ["Uruz"] = ["Aurochs Charge", "Tundra Stampede", "Iron Hide", "Bloodfrost", "Crushing Weight", "Mammoth Rush", "Stomp Echo", "Avalanche"],
        ["Othala"] = ["Hearthstone", "Homeward Tide", "Frost Keep", "Warm Hearth", "Ancestral Ward", "Kinship Surge", "Ancestor's Echo", "Winter Citadel"],
        ["Berkano"] = ["Birch Lash", "Spring Thaw", "Bark Skin", "Lifebloom", "Purifying Root", "Renewal Surge", "Verdant Echo", "Bloom Burst"],
        ["Laguz"] = ["Water Lance", "Tidal Wave", "Mist Veil", "Undertow", "Drowning Hex", "Riptide", "Rippling Echo", "Maelstrom"],
        // Fateweaver
        ["Perthro"] = ["Fate Dart", "Loom Wave", "Fortune's Ward", "Fate Leech", "Doom Lot", "Gambit Surge", "Twice-Cast Lot", "Dice of Doom"],
        ["Ansuz"] = ["Word of Power", "Psalm Wave", "Sacred Ward", "Silver Tongue", "Silence", "Command Surge", "Litany", "Divine Decree"],
        ["Tiwaz"] = ["Spear of Justice", "Verdict Wave", "Oath Shield", "Tithe", "Sentence", "Righteous Surge", "Echo of Law", "Judgement"],
        ["Mannaz"] = ["Mind Spike", "Psychic Wave", "Mind Ward", "Thought Leech", "Brand of Doubt", "Insight Surge", "Mirror Mind", "Mindbreak"],
        ["Gebo"] = ["Gift Arrow", "Tide of Trade", "Gift of Shelter", "Bargain", "Poisoned Gift", "Fair Exchange", "Returned Favour", "Grand Bargain"],
        ["Fehu"] = ["Gold Coin", "Wealth Tide", "Golden Ward", "Tax Collector", "Greed Curse", "Windfall", "Compound Interest", "Treasure Burst"],
        // Gravebound
        ["Eihwaz"] = ["Yew Arrow", "Grave Tide", "Bone Ward", "Lifetap", "Death Mark", "Rebirth Surge", "Second Life", "Last Breath"],
        ["Jera"] = ["Scythe", "Reaping Wave", "Harvest Ward", "Feast", "Blight", "Bounty Surge", "Season's Echo", "Grim Harvest"],
        ["Ingwaz"] = ["Seed Shot", "Spore Cloud", "Root Shield", "Parasite", "Rot Seed", "Sprout Surge", "Second Sowing", "Corpse Bloom"],
        ["Raidho"] = ["Wanderer's Strike", "Road of Souls", "Waystone", "Toll of the Road", "Lost Road", "Spirit March", "Footsteps", "Final Journey"],
        ["Ehwaz"] = ["Hoofstrike", "Night Ride", "Shield Mare", "Steed's Hunger", "Withering Ride", "Gallop", "Hoofbeat Echo", "Ghost Charge"],
        ["Wunjo"] = ["Mocking Bolt", "Merry Wave", "Joyful Ward", "Stolen Joy", "Jester's Curse", "Revel Surge", "Laughing Echo", "Last Laugh"]
    };

    // What each form does to the spell it delivers.
    private static readonly Dictionary<string, string> FormText = new()
    {
        ["Bolt"] = "+2 damage",
        ["Wave"] = "−1 damage, ignores shields",
        ["Ward"] = "turns the damage into shield (at least 2); the rune's effect still happens",
        ["Drain"] = "−1 damage, heal what you deal",
        ["Curse"] = "−1 damage, the rune's effect is 1 stronger",
        ["Surge"] = "gain 1 mana",
        ["Echo"] = "casts again next round at half power, effect in full",
        ["Nova"] = "+4 damage, 3 recoil"
    };

    public static string Name(string rune, string form)
    {
        var index = CombatEngine.GetForms().ToList().IndexOf(form);
        return Names.TryGetValue(rune, out var list) && index >= 0 ? list[index] : $"{rune} {form}";
    }

    public static IReadOnlyList<string> NamesFor(string rune) => Names.TryGetValue(rune, out var list) ? list : [];

    public static IEnumerable<string> AllNames => Names.Values.SelectMany(x => x);

    public static string DescribeForm(string form) => FormText.GetValueOrDefault(form, "");

    // One line for a whole spell, for example "Fireball: 6 damage, Burn 2".
    public static string Describe(string rune, string form) => $"{CombatEngine.DescribeRune(rune)} · {DescribeForm(form)}";
}
