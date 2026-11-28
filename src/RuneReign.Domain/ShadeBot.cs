namespace RuneReign.Domain;

public sealed record ShadeShaping(string? PickForm);

// The computer opponent for practice duels. Both players' dice are rolled in the open at the
// start of each turn, so the Shade reads the board the same way a player does.
public static partial class ShadeBot
{
    public const string Easy = "easy";
    public const string Hard = "hard";
    // The guided first duel. Plays like Easy.
    public const string Tutorial = "tutorial";
    // Only met on the top floors of the Shade Gauntlet, so it is not offered as a practice choice.
    public const string Master = "master";
    private static readonly string[] States = ["Break", "Flow", "Bind"];

    // The difficulties a player can pick for a practice duel.
    public static bool IsDifficulty(string? value) => value is Easy or Hard or Tutorial;

    // Hard and Master both spend mana and read the player; Easy and the tutorial do not.
    private static bool Reads(string difficulty) => difficulty is Hard or Master;

    // The state that beats the given one: Break beats Flow, Flow beats Bind, Bind beats Break.
    public static string Counter(string state) => state switch
    {
        "Flow" => "Break",
        "Bind" => "Flow",
        _ => "Bind"
    };

    private static int Clash(string mine, string theirs) =>
        mine == theirs ? 0 : Counter(theirs) == mine ? 1 : -1;

    // Shaping happens at the start of the turn, before either side declares, so the player can see it.
    // The Master also uses the player's dice and habits to pick a form that sets up a winning commit.
    public static ShadeShaping Shape(string difficulty, string form, int mana, int hp, int opponentHp,
        string? opponentForm = null, IReadOnlyList<string>? opponentHistory = null, IReadOnlyList<string>? myHistory = null)
    {
        if (!Reads(difficulty) || mana < CombatEngine.FormPickCost) return new ShadeShaping(null);
        // Badly hurt: heal.
        if (hp <= 10 && form != "Drain") return new ShadeShaping("Drain");
        // Opponent is low and the Shade can take the recoil: go for the finish.
        if (opponentHp <= 12 && hp > 8 && form != "Nova") return new ShadeShaping("Nova");
        if (difficulty != Master || opponentForm is null) return new ShadeShaping(null);

        // Master: work out which state wins against what the player is likely to declare, and make sure the
        // Shade's own D8 commits to it, so winning the clash also earns the +2. It keeps 1 mana back for later
        // turns unless the read is strong.
        var odds = Predict(opponentForm, opponentHistory ?? [], myHistory);
        var likely = odds.OrderByDescending(x => x.Value).First();
        var want = Counter(likely.Key);
        if (CombatEngine.GetFormState(form) == want) return new ShadeShaping(null);
        if (mana < CombatEngine.FormPickCost + 1 && likely.Value < 0.5) return new ShadeShaping(null);
        return new ShadeShaping(BestForm(want, hp));
    }

    // The strongest form of a state the Shade can afford to cast: Nova's recoil is skipped when it is low.
    public static string BestForm(string state, int hp) => state switch
    {
        "Break" => hp > 10 ? "Nova" : "Bolt",
        "Flow" => "Surge",
        _ => hp <= 18 ? "Drain" : "Curse"
    };

    // How likely the opponent is to declare each state, from what is on the table.
    // With the Shade's own history (Master only), it also expects the player to answer the Shade's last state.
    public static Dictionary<string, double> Predict(string opponentForm, IReadOnlyList<string> opponentHistory, IReadOnlyList<string>? myHistory = null)
    {
        var odds = States.ToDictionary(x => x, _ => 1.0);
        // Players like to commit their form for the +2.
        odds[CombatEngine.GetFormState(opponentForm)] += 1.5;
        // ...and they tend to repeat themselves.
        if (opponentHistory.Count > 0 && odds.ContainsKey(opponentHistory[^1])) odds[opponentHistory[^1]] += 0.8;
        if (opponentHistory.Count > 1 && opponentHistory[^1] == opponentHistory[^2]) odds[opponentHistory[^1]] += 0.6;
        if (myHistory is not null)
        {
            // Their favourite state over the whole history counts a little.
            foreach (var state in opponentHistory.Where(odds.ContainsKey)) odds[state] += 0.25;
            // Players who just lost a clash often switch to the state that beats what beat them.
            if (myHistory.Count > 0 && odds.ContainsKey(Counter(myHistory[^1]))) odds[Counter(myHistory[^1])] += 0.7;
        }
        var total = odds.Values.Sum();
        return odds.ToDictionary(x => x.Key, x => x.Value / total);
    }

    public static string Declare(string difficulty, string myForm, string opponentForm, IReadOnlyList<string> opponentHistory, Random random,
        IReadOnlyList<string>? myHistory = null)
    {
        var myCommit = CombatEngine.GetFormState(myForm);
        if (!Reads(difficulty))
            // Easy: commits to its own form half the time, otherwise picks at random.
            return random.NextDouble() < 0.5 ? myCommit : States[random.Next(States.Length)];

        // Hard: pick the state with the best expected clash, valuing its own commit bonus,
        // but stay a little unpredictable so it cannot be read perfectly in return.
        // Master reads deeper (its own history too) and is less random.
        var master = difficulty == Master;
        if (random.NextDouble() < (master ? 0.07 : 0.15)) return States[random.Next(States.Length)];
        var odds = Predict(opponentForm, opponentHistory, master ? myHistory : null);
        var best = States
            .Select(state => (state, score: odds.Sum(o => o.Value * Clash(state, o.Key)) + (state == myCommit ? 0.35 : 0)))
            .OrderByDescending(x => x.score)
            .First();
        return best.state;
    }
}
