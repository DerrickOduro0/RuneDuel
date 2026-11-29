namespace RuneReign.Domain;

// What a talisman changes inside one round's resolution.
public sealed record TalismanRoundEffects(bool CommitAnyState = false, bool BlockWinnerBonusIfLost = false)
{
    public static readonly TalismanRoundEffects None = new();
}

// A player's talisman during a duel: which one, how many charges are spent, and short-lived flags.
public sealed record TalismanState(string? Key, int Uses = 0, string Flags = "")
{
    public bool Has(string flag) => Flags.Split(',', StringSplitOptions.RemoveEmptyEntries).Contains(flag);
    public TalismanState With(string flag) => Has(flag) ? this : this with { Flags = string.Join(",", Flags.Split(',', StringSplitOptions.RemoveEmptyEntries).Append(flag)) };
    public TalismanState Without(string flag) => this with { Flags = string.Join(",", Flags.Split(',', StringSplitOptions.RemoveEmptyEntries).Where(x => x != flag)) };
}

// How one talisman plays: which of the built-in rules it follows, and its numbers.
// Charges: uses per duel (0 = every time, for rules that trigger on their own).
public sealed record TalismanSpec(string Rule, int Charges, int ManaCost = 0, int HpCost = 0, int StartHp = 30, int StartManaChange = 0);

// Talismans bend one rule each. They never add flat damage, health or shield.
// The definitions (names, prices, text) live in the database. Each follows one of the built-in rules below;
// an admin can make new talismans that follow a built-in rule with their own charges and costs.
public static class Talismans
{
    public const string LuckyKnot = "lucky-knot";       // first reroll each duel is free
    public const string MirrorShard = "mirror-shard";   // active: flip the D8 to its opposite face (1 mana)
    public const string EmberCoal = "ember-coal";       // lose a clash: +1 mana. Start with 1 less mana
    public const string IronSeal = "iron-seal";         // once: when you lose a clash, the winner gets no +2. Start at 28 HP
    public const string GamblersCoin = "gamblers-coin"; // active x2: reroll D6 and D8 together (1 HP each)
    public const string PatientStone = "patient-stone"; // active x2: +1 mana now, but no other shaping this turn
    public const string SecondWind = "second-wind";     // once: first time HP drops to 10 or less, +1 mana and a free reroll
    public const string TwinMark = "twin-mark";         // active once: any state you declare this turn earns the +2 (2 mana)

    // Per-turn flags.
    public const string FlagStill = "still";       // Patient Stone used: no other shaping this turn
    public const string FlagTwin = "twin";         // Twin Mark active this turn
    public const string FlagFreeRoll = "freeroll"; // Second Wind: next reroll is free
    public const string FlagWindUsed = "wind";     // Second Wind already fired
    public const string FlagUsed = "used";         // an active talisman was used this turn

    // The built-in rules, which are also the original eight talismans.
    public static readonly string[] All = [LuckyKnot, MirrorShard, EmberCoal, IronSeal, GamblersCoin, PatientStone, SecondWind, TwinMark];

    public static readonly IReadOnlyDictionary<string, TalismanSpec> BuiltIn = new Dictionary<string, TalismanSpec>
    {
        [LuckyKnot] = new(LuckyKnot, 1),
        [MirrorShard] = new(MirrorShard, 1, ManaCost: 1),
        [EmberCoal] = new(EmberCoal, 0, StartManaChange: -1),
        [IronSeal] = new(IronSeal, 1, StartHp: 28),
        [GamblersCoin] = new(GamblersCoin, 2, HpCost: 1),
        [PatientStone] = new(PatientStone, 2),
        [SecondWind] = new(SecondWind, 1),
        [TwinMark] = new(TwinMark, 1, ManaCost: 2)
    };

    // Rules the player triggers with the Use button while shaping. The rest fire on their own.
    private static readonly string[] ActiveRules = [MirrorShard, GamblersCoin, PatientStone, TwinMark];

    // Talismans an admin made, keyed by their own key. Replaced as a whole when the catalog reloads.
    private static volatile IReadOnlyDictionary<string, TalismanSpec> custom = new Dictionary<string, TalismanSpec>();

    public static void SetCustom(IReadOnlyDictionary<string, TalismanSpec> specs) => custom = specs;

    public static bool IsRule(string? rule) => rule is not null && BuiltIn.ContainsKey(rule);

    public static TalismanSpec? Spec(string? key) =>
        key is null ? null : custom.TryGetValue(key, out var made) ? made : BuiltIn.GetValueOrDefault(key);

    // The built-in rule a talisman follows (its own key for the original eight).
    public static string? RuleOf(string? key) => Spec(key)?.Rule;

    public static bool IsKnown(string? key) => Spec(key) is not null;

    public static int Charges(string? key) => Spec(key)?.Charges ?? 0;

    public static bool IsActive(string? key) => RuleOf(key) is { } rule && ActiveRules.Contains(rule);

    public static int UseManaCost(string? key) => Spec(key)?.ManaCost ?? 0;
    public static int UseHpCost(string? key) => Spec(key)?.HpCost ?? 0;

    public static int StartHp(string? key) => Spec(key)?.StartHp ?? 30;
    public static int StartManaChange(string? key) => Spec(key)?.StartManaChange ?? 0;

    public static int ChargesLeft(TalismanState t) => Math.Max(0, Charges(t.Key) - t.Uses);

    // The opposite D8 face: Bolt <-> Nova, Wave <-> Echo, Ward <-> Surge, Drain <-> Curse.
    public static string FlipForm(string form)
    {
        var forms = CombatEngine.GetForms();
        var index = forms.ToList().IndexOf(form);
        return index < 0 ? form : forms[forms.Count - 1 - index];
    }

    // Shaping is blocked for the rest of the turn after Patient Stone.
    public static bool ShapingLocked(TalismanState t) => t.Has(FlagStill);

    // The next reroll is free from Lucky Knot (once per charge) or Second Wind.
    public static bool RerollIsFree(TalismanState t) =>
        (RuleOf(t.Key) == LuckyKnot && t.Uses < Charges(t.Key)) || t.Has(FlagFreeRoll);

    // Called when a reroll is made; spends the free reroll if there was one.
    public static (TalismanState State, bool Fired) SpendReroll(TalismanState t)
    {
        if (t.Has(FlagFreeRoll)) return (t.Without(FlagFreeRoll), true);
        if (RuleOf(t.Key) == LuckyKnot && t.Uses < Charges(t.Key)) return (t with { Uses = t.Uses + 1 }, true);
        return (t, false);
    }

    public static TalismanRoundEffects RoundEffects(TalismanState t) => new(
        CommitAnyState: RuleOf(t.Key) == TwinMark && t.Has(FlagTwin),
        BlockWinnerBonusIfLost: RuleOf(t.Key) == IronSeal && t.Uses < Charges(t.Key));

    // After the round: triggered talismans react. clash: 1 = this player won it, -1 = lost it, 0 = even.
    public static (TalismanState State, int Mana, bool Fired) AfterRound(TalismanState t, int clash, bool bonusBlocked, int hp, int mana)
    {
        var fired = false;
        var rule = RuleOf(t.Key);
        var charges = Charges(t.Key);
        if (rule == IronSeal && bonusBlocked) { t = t with { Uses = t.Uses + 1 }; fired = true; }
        // Ember Coal: every lost clash, or only as many as its charges when it has a limit.
        if (rule == EmberCoal && clash < 0 && (charges == 0 || t.Uses < charges))
        {
            mana = Math.Min(CombatEngine.ManaCap, mana + 1);
            if (charges > 0) t = t with { Uses = t.Uses + 1 };
            fired = true;
        }
        if (rule == SecondWind && !t.Has(FlagWindUsed) && hp > 0 && hp <= 10)
        {
            t = t.With(FlagWindUsed).With(FlagFreeRoll) with { Uses = t.Uses + 1 };
            mana = Math.Min(CombatEngine.ManaCap, mana + 1);
            fired = true;
        }
        return (t, mana, fired);
    }

    // Clears flags that last one turn.
    public static TalismanState NewTurn(TalismanState t) => t.Without(FlagStill).Without(FlagTwin).Without(FlagUsed);
}
