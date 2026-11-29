using RuneReign.Domain;
using Xunit;

namespace RuneReign.Tests;

public class TrialRuleTests
{
    private static readonly CombatPlayerState Fresh = new(30, 0, 0);
    private static TrialRoundEffects Round(string key, int turn = 1) => WeeklyTrials.Find(key)!.ForRound(turn);

    [Fact]
    public void Default_effects_play_the_normal_rules()
    {
        var a = new CombatAction("Kenaz", "Bolt", "Break");
        var b = new CombatAction("Isa", "Surge", "Flow");
        var normal = CombatEngine.Resolve("Flamecaller", a, Fresh, "Frostwarden", b, Fresh);
        var none = CombatEngine.Resolve("Flamecaller", a, Fresh, "Frostwarden", b, Fresh, trial: TrialRoundEffects.None);
        Assert.Equal(normal.PlayerA, none.PlayerA);
        Assert.Equal(normal.PlayerB, none.PlayerB);
    }

    [Fact]
    public void Double_mana_gains_two_each_turn_and_starts_higher()
    {
        var rule = WeeklyTrials.Find("double-mana")!;
        Assert.Equal(2, rule.StartManaBonus);
        // Bolt, not Surge: Surge would add a mana of its own.
        var a = new CombatAction("Kenaz", "Bolt", "Bind");
        var b = new CombatAction("Isa", "Bolt", "Bind");
        var normal = CombatEngine.Resolve("Flamecaller", a, Fresh, "Frostwarden", b, Fresh);
        var trial = CombatEngine.Resolve("Flamecaller", a, Fresh, "Frostwarden", b, Fresh, trial: rule.ForRound(1));
        Assert.Equal(1, normal.PlayerA.Mana);
        Assert.Equal(2, trial.PlayerA.Mana);
        Assert.Equal(2, trial.PlayerB.Mana);
        // The cap still holds.
        var full = CombatEngine.Resolve("Flamecaller", a, Fresh with { Mana = 4 }, "Frostwarden", b, Fresh, trial: rule.ForRound(1));
        Assert.Equal(CombatEngine.ManaCap, full.PlayerA.Mana);
    }

    [Fact]
    public void Glass_mages_start_at_twenty_and_cannot_heal_above_it()
    {
        Assert.Equal(20, WeeklyTrials.Find("glass-mages")!.StartHp);
        // Berkano heals 3; the Flamecaller's Ward deals nothing.
        var a = new CombatAction("Berkano", "Surge", "Bind");
        var b = new CombatAction("Kenaz", "Ward", "Bind");
        var hurt = Fresh with { Hp = 19 };
        var normal = CombatEngine.Resolve("Frostwarden", a, hurt, "Flamecaller", b, Fresh);
        var trial = CombatEngine.Resolve("Frostwarden", a, hurt, "Flamecaller", b, Fresh, trial: Round("glass-mages"));
        Assert.Equal(22, normal.PlayerA.Hp);
        Assert.Equal(20, trial.PlayerA.Hp);
    }

    [Fact]
    public void No_shields_means_nothing_blocks_and_nothing_is_kept()
    {
        // Algiz raises 4 shield; Kenaz + Surge hits for 4. A Frostwarden normally keeps the leftover.
        var a = new CombatAction("Algiz", "Surge", "Bind");
        var b = new CombatAction("Kenaz", "Surge", "Bind");
        var stored = Fresh with { Shield = 3 };
        var normal = CombatEngine.Resolve("Frostwarden", a, stored, "Flamecaller", b, Fresh);
        var trial = CombatEngine.Resolve("Frostwarden", a, stored, "Flamecaller", b, Fresh, trial: Round("no-shields"));
        Assert.Equal(30, normal.PlayerA.Hp);
        Assert.True(normal.PlayerA.Shield > 0);
        Assert.Equal(26, trial.PlayerA.Hp);
        Assert.Equal(0, trial.PlayerA.Shield);
    }

    [Fact]
    public void No_shields_also_cancels_the_clash_shield_bonus()
    {
        // Ward (a Bind form) wins the clash as Bind over Break: normally a big shield.
        var a = new CombatAction("Isa", "Ward", "Bind");
        var b = new CombatAction("Kenaz", "Bolt", "Break");
        var trial = CombatEngine.Resolve("Frostwarden", a, Fresh, "Flamecaller", b, Fresh, trial: Round("no-shields"));
        Assert.Equal(0, trial.PlayerA.Shield);
        Assert.True(trial.PlayerA.Hp < 30);
    }

    [Fact]
    public void Wild_runes_is_the_only_trial_with_free_rerolls()
    {
        Assert.True(WeeklyTrials.Find("wild-runes")!.FreeReroll);
        Assert.Single(WeeklyTrials.All, x => x.FreeReroll);
    }

    [Fact]
    public void Sudden_ruin_adds_one_damage_from_turn_eight()
    {
        Assert.Equal(0, Round("sudden-ruin", 7).DamageBonus);
        Assert.Equal(1, Round("sudden-ruin", 8).DamageBonus);
        Assert.Equal(1, Round("sudden-ruin", 20).DamageBonus);

        var a = new CombatAction("Isa", "Surge", "Bind");    // 4 damage
        var b = new CombatAction("Kenaz", "Surge", "Bind");  // 4 damage
        var early = CombatEngine.Resolve("Frostwarden", a, Fresh, "Flamecaller", b, Fresh, trial: Round("sudden-ruin", 7));
        var late = CombatEngine.Resolve("Frostwarden", a, Fresh, "Flamecaller", b, Fresh, trial: Round("sudden-ruin", 8));
        Assert.Equal(26, early.PlayerA.Hp);
        Assert.Equal(26, early.PlayerB.Hp);
        Assert.Equal(25, late.PlayerA.Hp);
        Assert.Equal(25, late.PlayerB.Hp);
    }

    [Fact]
    public void Sudden_ruin_does_not_make_a_ward_hit()
    {
        var a = new CombatAction("Isa", "Ward", "Bind");
        var b = new CombatAction("Berkano", "Surge", "Bind");
        var late = CombatEngine.Resolve("Frostwarden", a, Fresh, "Frostwarden", b, Fresh, trial: Round("sudden-ruin", 9));
        Assert.Equal(30, late.PlayerB.Hp);
    }

    [Fact]
    public void Sharp_triangle_doubles_the_clash_damage_bonus()
    {
        // Kenaz + Bolt declared as Break beats Flow and commits: 6 damage, +2 normally, +4 in the trial.
        var a = new CombatAction("Kenaz", "Bolt", "Break");
        var b = new CombatAction("Isa", "Surge", "Flow");
        var normal = CombatEngine.Resolve("Flamecaller", a, Fresh, "Frostwarden", b, Fresh);
        var trial = CombatEngine.Resolve("Flamecaller", a, Fresh, "Frostwarden", b, Fresh, trial: Round("sharp-triangle"));
        Assert.Equal(22, normal.PlayerB.Hp);
        Assert.Equal(20, trial.PlayerB.Hp);
        // The loser's side is unchanged.
        Assert.Equal(normal.PlayerA.Hp, trial.PlayerA.Hp);
    }

    [Fact]
    public void The_week_number_picks_the_trial_and_an_override_wins()
    {
        var monday = new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc);  // ISO week 48
        var sunday = new DateTime(2026, 11, 29, 23, 59, 0, DateTimeKind.Utc);
        Assert.Equal(WeeklyTrials.All[47 % WeeklyTrials.All.Count], WeeklyTrials.ForWeek(monday));
        Assert.Equal(WeeklyTrials.ForWeek(monday), WeeklyTrials.ForWeek(sunday));
        Assert.NotEqual(WeeklyTrials.ForWeek(monday), WeeklyTrials.ForWeek(monday.AddDays(7)));
        Assert.Equal("no-shields", WeeklyTrials.ForWeek(monday, "no-shields").Key);
        // An unknown override falls back to the rotation.
        Assert.Equal(WeeklyTrials.ForWeek(monday), WeeklyTrials.ForWeek(monday, "not-a-trial"));
    }

    [Fact]
    public void Rotation_is_the_next_monday_at_midnight_utc()
    {
        var thursday = new DateTime(2026, 11, 26, 15, 30, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc), WeeklyTrials.NextRotationUtc(thursday));
        Assert.Equal(new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc), WeeklyTrials.WeekStartUtc(thursday));
        var monday = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc), WeeklyTrials.NextRotationUtc(monday));
    }

    [Fact]
    public void Trial_keys_are_unique_and_short_enough_to_store()
    {
        Assert.Equal(WeeklyTrials.All.Count, WeeklyTrials.All.Select(x => x.Key).Distinct().Count());
        Assert.All(WeeklyTrials.All, x => Assert.True(x.Key.Length <= 32));
    }
}
