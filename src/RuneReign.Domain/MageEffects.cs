using System.Globalization;

namespace RuneReign.Domain;

// The lasting effects on one mage between rounds. Saved on the duel as a short text, for example "burn=2;chill=1".
public sealed record MageEffects
{
    public static readonly MageEffects None = new();

    public int Burn { get; init; }        // lose this much at the end of the round, then it drops by 1
    public int Chill { get; init; }       // rounds left: your spell deals 2 less and heals 2 less
    public int Frozen { get; init; }      // turns left: no reroll, no D8 pick, no shift, no talisman
    public int Mark { get; init; }        // the next hit you take deals this much more
    public int Hex { get; init; }         // spells left whose rune effect does nothing
    public int Wither { get; init; }      // rounds left: healing and Regen are halved
    public int Regen { get; init; }       // heal this much at the end of the round, then it drops by 1
    public int Seed { get; init; }        // damage that lands on you at the end of next round, ignoring shields
    public int Soul { get; init; }        // Gravebound: gained by taking 4+ damage in a round, up to 5
    public int Momentum { get; init; }    // Ehwaz: your next spell deals this much more
    public bool Foresight { get; init; }  // Perthro: your next reroll is free
    public bool UndyingUsed { get; init; }// Eihwaz: the once-per-duel save has been spent
    public string? EchoRune { get; init; }// Echo: the spell that casts again this round at half power
    public string? EchoForm { get; init; }

    public const int MaxBurn = 6;
    public const int MaxRegen = 6;
    public const int MaxSoul = 5;

    public bool IsEmpty => this == None;

    public string Encode()
    {
        var parts = new List<string>();
        void Add(string key, int value) { if (value != 0) parts.Add($"{key}={value.ToString(CultureInfo.InvariantCulture)}"); }
        Add("burn", Burn); Add("chill", Chill); Add("frozen", Frozen); Add("mark", Mark); Add("hex", Hex);
        Add("wither", Wither); Add("regen", Regen); Add("seed", Seed); Add("soul", Soul); Add("momentum", Momentum);
        if (Foresight) parts.Add("foresight=1");
        if (UndyingUsed) parts.Add("undying=1");
        if (EchoRune is not null && EchoForm is not null) parts.Add($"echo={EchoRune}/{EchoForm}");
        return string.Join(";", parts);
    }

    public static MageEffects Decode(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return None;
        var e = None;
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            if (pair.Length != 2) continue;
            var key = pair[0].Trim();
            var raw = pair[1].Trim();
            if (key == "echo")
            {
                var spell = raw.Split('/');
                if (spell.Length == 2) e = e with { EchoRune = spell[0], EchoForm = spell[1] };
                continue;
            }
            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)) continue;
            e = key switch
            {
                "burn" => e with { Burn = n }, "chill" => e with { Chill = n }, "frozen" => e with { Frozen = n },
                "mark" => e with { Mark = n }, "hex" => e with { Hex = n }, "wither" => e with { Wither = n },
                "regen" => e with { Regen = n }, "seed" => e with { Seed = n }, "soul" => e with { Soul = n },
                "momentum" => e with { Momentum = n }, "foresight" => e with { Foresight = n != 0 },
                "undying" => e with { UndyingUsed = n != 0 }, _ => e
            };
        }
        return e;
    }

    // The effects worth showing on a mage's plate, as (key, label, value) for the client.
    public IEnumerable<(string Key, string Name, int Value)> Visible()
    {
        if (Burn > 0) yield return ("burn", "Burn", Burn);
        if (Chill > 0) yield return ("chill", "Chill", Chill);
        if (Frozen > 0) yield return ("freeze", "Freeze", Frozen);
        if (Mark > 0) yield return ("mark", "Mark", Mark);
        if (Hex > 0) yield return ("hex", "Hex", Hex);
        if (Wither > 0) yield return ("wither", "Wither", Wither);
        if (Regen > 0) yield return ("regen", "Regen", Regen);
        if (Seed > 0) yield return ("seed", "Seed", Seed);
        if (Soul > 0) yield return ("soul", "Soul", Soul);
        if (Momentum > 0) yield return ("momentum", "Momentum", Momentum);
        if (Foresight) yield return ("foresight", "Foresight", 1);
        if (EchoRune is not null && EchoForm is not null) yield return ("echo", $"Echo: {SpellBook.Name(EchoRune, EchoForm)}", 1);
    }

    // The effects glossary, for the codex and the duel's effect tooltips.
    public static readonly (string Key, string Name, string Text)[] Glossary =
    [
        ("burn", "Burn", "Lose that much HP at the end of each round, ignoring shields. Burn then drops by 1. Stacks up to 6."),
        ("chill", "Chill", "Your next spell deals 2 less damage and heals 2 less."),
        ("freeze", "Freeze", "You cannot shape your dice next turn: no reroll, no D8 pick, no shift and no talisman."),
        ("mark", "Mark", "The next hit you take deals that much more."),
        ("hex", "Hex", "Your next rune's effect does nothing. Its numbers still count."),
        ("wither", "Wither", "Your healing and Regen are halved."),
        ("regen", "Regen", "Heal that much at the end of each round. Regen then drops by 1."),
        ("thorns", "Thorns", "Anyone whose spell hits you this round takes that much damage."),
        ("shatter", "Shatter", "Breaks all of the enemy's shield, stored shield included, before the hit lands."),
        ("seed", "Seed", "Deals its damage at the end of next round, ignoring shields."),
        ("soul", "Soul", "Gravebound only. Gain 1 Soul each round you lose 4 or more HP to the enemy. Up to 5."),
        ("undying", "Undying", "If this round would kill you, you survive on 1 HP. Once per duel."),
        ("momentum", "Momentum", "Your next spell deals that much more damage."),
        ("foresight", "Foresight", "Your next reroll is free."),
        ("echo", "Echo", "The spell casts again next round at half power. Its effect repeats in full, with no recoil and no mana.")
    ];
}
