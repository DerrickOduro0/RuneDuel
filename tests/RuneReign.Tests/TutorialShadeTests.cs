using RuneReign.Domain;
using Xunit;

namespace RuneReign.Tests;

// The tutorial Shade follows a script so each round's lesson really happens on the table.
public class TutorialShadeTests
{
    private static readonly string[] States = ["Break", "Flow", "Bind"];
    private static readonly IReadOnlyList<string> Forms = CombatEngine.GetForms();

    // Every combination of the Shade's form and the player's declared state, for the given round.
    private static IEnumerable<(string ShadeForm, string Player, string Shade)> Round(int turn)
    {
        var random = new Random(1);
        foreach (var form in Forms)
            foreach (var player in States)
                yield return (form, player, ShadeBot.DeclareTutorial(turn, form, "Bolt", player, [], random));
    }

    private static int Clash(string mine, string theirs) => mine == theirs ? 0 : ShadeBot.BeatenBy(mine) == theirs ? 1 : -1;

    [Fact]
    public void Lessons_run_in_order_one_per_round()
    {
        Assert.Equal(TutorialLesson.Dice, ShadeBot.LessonFor(1));
        Assert.Equal(TutorialLesson.Triangle, ShadeBot.LessonFor(2));
        Assert.Equal(TutorialLesson.Reading, ShadeBot.LessonFor(3));
        Assert.Equal(TutorialLesson.Shaping, ShadeBot.LessonFor(4));
        Assert.Equal(TutorialLesson.ClassRule, ShadeBot.LessonFor(5));
        Assert.Equal(TutorialLesson.Talisman, ShadeBot.LessonFor(6));
        Assert.Null(ShadeBot.LessonFor(7));
        Assert.Equal(6, ShadeBot.TutorialLessons);
    }

    [Fact]
    public void Round_one_is_an_even_clash_so_it_is_only_about_the_dice()
    {
        foreach (var (_, player, shade) in Round(1)) Assert.Equal(player, shade);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public void Triangle_shaping_and_talisman_rounds_are_won_by_the_player_whatever_they_declare(int turn)
    {
        foreach (var (_, player, shade) in Round(turn)) Assert.Equal(1, Clash(player, shade));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    public void Reading_rounds_the_shade_declares_what_its_form_wants(int turn)
    {
        foreach (var (form, _, shade) in Round(turn)) Assert.Equal(CombatEngine.GetFormState(form), shade);
    }

    [Fact]
    public void Committing_in_round_two_earns_the_triangle_bonus()
    {
        // The player rolled Bolt (a Break form) and declared Break, as the lesson asks.
        var shade = ShadeBot.DeclareTutorial(2, "Ward", "Bolt", "Break", [], new Random(1));
        var result = CombatEngine.Resolve("Frostwarden", new("Isa", "Bolt", "Break"), new(), "Gravebound", new("Jera", "Ward", shade), new());
        Assert.Equal(0, result.ClashWinner);
        Assert.Contains("triangle bonus", result.Log);
    }

    [Fact]
    public void After_the_lessons_the_shade_plays_freely()
    {
        var random = new Random(7);
        var picks = Enumerable.Range(0, 300).Select(_ => ShadeBot.DeclareTutorial(7, "Bolt", "Bolt", "Break", [], random)).Distinct().Count();
        Assert.Equal(3, picks);
    }

    [Fact]
    public void Nobody_falls_before_the_last_lesson()
    {
        var lethal = new CombatResult(new CombatPlayerState(Hp: 12), new CombatPlayerState(Hp: 0), "", "A", "B", false) { ClashWinner = 0 };
        for (var turn = 1; turn < ShadeBot.TutorialLessons; turn++)
        {
            var guarded = ShadeBot.TutorialGuard(turn, lethal);
            Assert.Null(guarded.Winner);
            Assert.False(guarded.IsDraw);
            Assert.Equal(1, guarded.PlayerB.Hp);
            Assert.Equal(12, guarded.PlayerA.Hp);
            Assert.Equal(0, guarded.ClashWinner);
        }

        var draw = new CombatResult(new CombatPlayerState(Hp: 0), new CombatPlayerState(Hp: 0), "", null, null, true);
        var saved = ShadeBot.TutorialGuard(3, draw);
        Assert.Equal((1, 1), (saved.PlayerA.Hp, saved.PlayerB.Hp));
        Assert.False(saved.IsDraw);
    }

    [Fact]
    public void From_the_last_lesson_on_the_duel_can_end()
    {
        var lethal = new CombatResult(new CombatPlayerState(), new CombatPlayerState(Hp: 0), "", "A", "B", false);
        Assert.Equal("A", ShadeBot.TutorialGuard(6, lethal).Winner);
        Assert.Equal("A", ShadeBot.TutorialGuard(9, lethal).Winner);
    }
}
