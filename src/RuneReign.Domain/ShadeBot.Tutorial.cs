namespace RuneReign.Domain;

// The ideas the tutorial teaches, one per round, in this order.
public enum TutorialLesson
{
    Dice = 1,
    Triangle = 2,
    Reading = 3,
    Shaping = 4,
    ClassRule = 5,
    Talisman = 6
}

// The tutorial duel is a scripted lesson. The Shade's declarations are chosen so that each round's lesson
// actually happens on the table, whatever the dice show. After the last lesson it plays like Easy.
public static partial class ShadeBot
{
    public const int TutorialLessons = 6;

    // Lent to the player for the tutorial so the talisman lesson has something to press.
    // Twin Mark pairs with the triangle lesson: any state you declare earns the +2.
    public const string TutorialTalisman = Talismans.TwinMark;

    public static TutorialLesson? LessonFor(int turn) =>
        turn is >= 1 and <= TutorialLessons ? (TutorialLesson)turn : null;

    // The state that the given one beats: Break beats Flow, Flow beats Bind, Bind beats Break.
    public static string BeatenBy(string state) => state switch
    {
        "Break" => "Flow",
        "Flow" => "Bind",
        _ => "Break"
    };

    // In practice duels the Shade declares after the player, so the tutorial Shade can arrange the clash
    // it needs for the lesson. playerState is what the player has just declared.
    public static string DeclareTutorial(int turn, string myForm, string opponentForm, string playerState, IReadOnlyList<string> opponentHistory, Random random) =>
        LessonFor(turn) switch
        {
            // Reading your dice: the Shade mirrors you, so the clash is even and the round is only about what the dice did.
            TutorialLesson.Dice => playerState,
            // The triangle: the Shade declares the state yours beats, so the first clash is a win.
            TutorialLesson.Triangle => BeatenBy(playerState),
            // Reading the opponent: the Shade declares exactly what its form wants, so reading its dice wins the round.
            TutorialLesson.Reading => CombatEngine.GetFormState(myForm),
            // Shaping: the shaped dice pay off with a won clash.
            TutorialLesson.Shaping => BeatenBy(playerState),
            // Your class rule: the Shade is readable again, so the player can focus on their rule.
            TutorialLesson.ClassRule => CombatEngine.GetFormState(myForm),
            // Talismans: a won clash, so Twin Mark's +2 lands.
            TutorialLesson.Talisman => BeatenBy(playerState),
            _ => Declare(Easy, myForm, opponentForm, opponentHistory, random)
        };

    // Nobody falls while lessons are still to come, so every lesson gets its round. Before the last lesson,
    // a mage who would drop to 0 is left on 1 HP and the duel carries on. turn is the round just played.
    public static CombatResult TutorialGuard(int turn, CombatResult result)
    {
        if (turn >= TutorialLessons || (result.Winner is null && !result.IsDraw)) return result;
        return result with
        {
            PlayerA = result.PlayerA with { Hp = Math.Max(1, result.PlayerA.Hp) },
            PlayerB = result.PlayerB with { Hp = Math.Max(1, result.PlayerB.Hp) },
            Winner = null,
            Loser = null,
            IsDraw = false
        };
    }
}
