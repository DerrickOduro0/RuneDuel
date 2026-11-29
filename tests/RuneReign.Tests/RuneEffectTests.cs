using RuneReign.Domain;
using Xunit;
using Xunit.Abstractions;

namespace RuneReign.Tests;

public class SpellBookTests
{
    [Fact]
    public void Every_rune_and_form_pair_has_its_own_name()
    {
        var names = CombatEngine.GetClasses().SelectMany(CombatEngine.GetRunes)
            .SelectMany(rune => CombatEngine.GetForms().Select(form => SpellBook.Name(rune, form))).ToList();
        Assert.Equal(192, names.Count);
        Assert.Equal(192, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(names, name => Assert.False(string.IsNullOrWhiteSpace(name)));
        Assert.Equal("Fireball", SpellBook.Name("Kenaz", "Bolt"));
    }

    [Fact]
    public void Every_rune_has_an_effect_and_every_form_a_description()
    {
        foreach (var rune in CombatEngine.GetClasses().SelectMany(CombatEngine.GetRunes))
            Assert.False(string.IsNullOrWhiteSpace(CombatEngine.RuneEffect(rune)), rune);
        foreach (var form in CombatEngine.GetForms())
            Assert.False(string.IsNullOrWhiteSpace(SpellBook.DescribeForm(form)), form);
    }

    [Fact]
    public void Effects_survive_being_saved_and_loaded()
    {
        var fx = new MageEffects { Burn = 3, Chill = 1, Frozen = 1, Mark = 4, Hex = 2, Wither = 2, Regen = 2, Seed = 3, Soul = 5, Momentum = 2, Foresight = true, UndyingUsed = true, EchoRune = "Kenaz", EchoForm = "Echo" };
        Assert.Equal(fx, MageEffects.Decode(fx.Encode()));
        Assert.Equal(MageEffects.None, MageEffects.Decode(""));
        Assert.Equal(MageEffects.None, MageEffects.Decode(null));
    }
}

public class RuneEffectTests
{
    private static readonly CombatPlayerState Fresh = new(30, 0, 0);

    private static CombatResult Duel(string classA, CombatAction a, string classB, CombatAction b, CombatPlayerState? stateA = null, CombatPlayerState? stateB = null) =>
        CombatEngine.Resolve(classA, a, stateA ?? Fresh, classB, b, stateB ?? Fresh);

    // A Fateweaver's Fehu + Surge: 3 damage, no shield, no heal and no effect on the other mage.
    private static readonly CombatAction Quiet = new("Fehu", "Surge", "Flow");

    [Fact]
    public void Kenaz_sets_burn_that_ticks_next_round_and_fades()
    {
        var first = Duel("Flamecaller", new("Kenaz", "Bolt", "Flow"), "Fateweaver", Quiet);
        Assert.Equal(2, first.PlayerB.Fx.Burn);
        // Next round the Burn deals 2 and drops to 1.
        var second = Duel("Flamecaller", new("Kenaz", "Ward", "Flow"), "Fateweaver", Quiet, first.PlayerA, first.PlayerB);
        Assert.Equal(first.PlayerB.Hp - 2, second.PlayerB.Hp);
        Assert.Equal(1 + 2, second.PlayerB.Fx.Burn); // the old Burn drops to 1, and the new Kenaz adds 2
    }

    [Fact]
    public void Curse_makes_the_effect_one_stronger()
    {
        var result = Duel("Flamecaller", new("Kenaz", "Curse", "Flow"), "Fateweaver", Quiet);
        Assert.Equal(3, result.PlayerB.Fx.Burn);
        var mark = Duel("Fateweaver", new("Mannaz", "Curse", "Flow"), "Fateweaver", Quiet);
        Assert.Equal(4, mark.PlayerB.Fx.Mark);
    }

    [Fact]
    public void Dagaz_ignites_the_burn_for_burst_damage()
    {
        var burning = Fresh with { Effects = new MageEffects { Burn = 3 } };
        var result = Duel("Flamecaller", new("Dagaz", "Surge", "Flow"), "Fateweaver", Quiet, stateB: burning);
        // 4 + 2 per Burn = 10, and the Burn is spent rather than ticking.
        Assert.Equal(20, result.PlayerB.Hp);
        Assert.Equal(0, result.PlayerB.Fx.Burn);
    }

    [Fact]
    public void Hagalaz_shatters_stored_shield()
    {
        var walled = Fresh with { Shield = 8 };
        var result = Duel("Flamecaller", new("Hagalaz", "Surge", "Flow"), "Frostwarden", new("Algiz", "Surge", "Flow"), stateB: walled);
        Assert.Equal(25, result.PlayerB.Hp);
        Assert.Equal(0, result.PlayerB.Shield);
    }

    [Fact]
    public void Chill_weakens_the_next_spell_and_laguz_turns_it_into_freeze()
    {
        var chilled = Duel("Frostwarden", new("Isa", "Surge", "Flow"), "Flamecaller", new("Sowilo", "Surge", "Flow"));
        Assert.Equal(1, chilled.PlayerB.Fx.Chill);
        // The Chilled Flamecaller's Sowilo hits for 4 - 2 = 2.
        var weak = Duel("Frostwarden", new("Laguz", "Surge", "Flow"), "Flamecaller", new("Sowilo", "Surge", "Flow"), chilled.PlayerA, chilled.PlayerB);
        Assert.Equal(chilled.PlayerA.Hp - 2, weak.PlayerA.Hp);
        // Laguz on a Chilled mage Freezes them.
        Assert.Equal(1, weak.PlayerB.Fx.Frozen);
        Assert.Equal(0, weak.PlayerB.Fx.Chill);
    }

    [Fact]
    public void Mark_adds_to_the_next_hit_then_is_spent()
    {
        var marked = Fresh with { Effects = new MageEffects { Mark = 3 } };
        var result = Duel("Fateweaver", new("Tiwaz", "Surge", "Flow"), "Fateweaver", Quiet, stateB: marked);
        Assert.Equal(30 - 5 - 3, result.PlayerB.Hp);
        Assert.Equal(0, result.PlayerB.Fx.Mark);
    }

    [Fact]
    public void Hex_cancels_the_next_rune_effect_but_not_its_numbers()
    {
        var hexed = Fresh with { Effects = new MageEffects { Hex = 1 } };
        var result = Duel("Flamecaller", new("Kenaz", "Surge", "Flow"), "Fateweaver", Quiet, hexed);
        Assert.Equal(26, result.PlayerB.Hp);
        Assert.Equal(0, result.PlayerB.Fx.Burn);
        Assert.Equal(0, result.PlayerA.Fx.Hex);
    }

    [Fact]
    public void Ingwaz_seed_bursts_a_round_later_through_shields()
    {
        var planted = Duel("Gravebound", new("Ingwaz", "Surge", "Flow"), "Fateweaver", Quiet);
        Assert.Equal(4, planted.PlayerB.Fx.Seed);
        var walled = planted.PlayerB with { Shield = 8 };
        var burst = Duel("Gravebound", new("Jera", "Ward", "Flow"), "Fateweaver", Quiet, planted.PlayerA, walled);
        Assert.Equal(walled.Hp - 4, burst.PlayerB.Hp);
        Assert.Equal(0, burst.PlayerB.Fx.Seed);
    }

    [Fact]
    public void Gravebound_gains_soul_from_big_hits_and_raidho_spends_none()
    {
        var hit = Duel("Gravebound", new("Jera", "Ward", "Flow"), "Flamecaller", new("Hagalaz", "Bolt", "Flow"));
        Assert.Equal(1, hit.PlayerA.Fx.Soul);
        var souls = Fresh with { Effects = new MageEffects { Soul = 3 } };
        var road = Duel("Gravebound", new("Raidho", "Surge", "Flow"), "Fateweaver", Quiet, souls);
        Assert.Equal(30 - (2 + 3), road.PlayerB.Hp);
        Assert.Equal(3, road.PlayerA.Fx.Soul);
    }

    [Fact]
    public void Jera_spends_every_soul_to_heal()
    {
        var souls = new CombatPlayerState(10, 0, 0, new MageEffects { Soul = 4 });
        var result = Duel("Gravebound", new("Jera", "Ward", "Flow"), "Frostwarden", new("Berkano", "Surge", "Flow"), souls);
        Assert.Equal(18, result.PlayerA.Hp);
        Assert.Equal(0, result.PlayerA.Fx.Soul);
    }

    [Fact]
    public void Eihwaz_survives_a_killing_round_once()
    {
        var low = new CombatPlayerState(3, 0, 0);
        var saved = Duel("Gravebound", new("Eihwaz", "Ward", "Flow"), "Flamecaller", new("Hagalaz", "Nova", "Flow"), low);
        Assert.Equal(1, saved.PlayerA.Hp);
        Assert.Null(saved.Winner);
        Assert.True(saved.PlayerA.Fx.UndyingUsed);
        var again = Duel("Gravebound", new("Eihwaz", "Ward", "Flow"), "Flamecaller", new("Hagalaz", "Nova", "Flow"), saved.PlayerA);
        Assert.Equal("B", again.Winner);
    }

    [Fact]
    public void Thurisaz_thorns_hurt_whoever_hits()
    {
        var result = Duel("Flamecaller", new("Thurisaz", "Ward", "Flow"), "Frostwarden", new("Isa", "Bolt", "Flow"));
        Assert.Equal(28, result.PlayerB.Hp);
    }

    [Fact]
    public void Echo_casts_again_next_round_at_half_power()
    {
        var first = Duel("Flamecaller", new("Kenaz", "Echo", "Flow"), "Fateweaver", Quiet);
        Assert.Equal("Kenaz", first.PlayerA.Fx.EchoRune);
        Assert.Equal(26, first.PlayerB.Hp);
        // Round two: a Ward deals nothing, but the echo hits for half of 4 and lays Burn 2 again on top of the old Burn's 1.
        var second = Duel("Flamecaller", new("Nauthiz", "Ward", "Flow"), "Fateweaver", Quiet, first.PlayerA, first.PlayerB);
        Assert.Equal(26 - 2 - 2, second.PlayerB.Hp);
        Assert.Equal(1 + 2 + 1, second.PlayerB.Fx.Burn); // old Burn 2 ticks to 1, the echo adds 2, Nauthiz adds 1
        Assert.Null(second.PlayerA.Fx.EchoRune);
    }

    [Fact]
    public void Surge_and_fehu_bring_mana_and_gebo_takes_it()
    {
        var rich = Duel("Fateweaver", new("Fehu", "Surge", "Flow"), "Fateweaver", Quiet);
        Assert.Equal(1 + 2 + 1, rich.PlayerA.Mana);
        var steal = Duel("Fateweaver", new("Gebo", "Bolt", "Flow"), "Frostwarden", new("Isa", "Bolt", "Flow"), stateB: Fresh with { Mana = 3 });
        Assert.Equal(2, steal.PlayerA.Mana);
        Assert.Equal(3, steal.PlayerB.Mana);
    }

    [Fact]
    public void Berkano_cleanses_bad_effects()
    {
        var cursed = new CombatPlayerState(20, 0, 0, new MageEffects { Burn = 4, Mark = 3, Seed = 3, Wither = 2 });
        var result = Duel("Frostwarden", new("Berkano", "Surge", "Flow"), "Flamecaller", new("Kenaz", "Ward", "Flow"), cursed);
        // Heal 3, halved by Wither to 1; no Burn tick and no Seed burst.
        Assert.Equal(21, result.PlayerA.Hp);
        Assert.Equal(0, result.PlayerA.Fx.Mark);
        Assert.Equal(0, result.PlayerA.Fx.Seed);
        Assert.Equal(2, result.PlayerA.Fx.Burn); // only the new Kenaz Burn
    }
}

// Bots play thousands of duels on the real engine. Each class must win 45-55% against the rest of the field.
public class ClassBalanceTests(ITestOutputHelper output)
{
    private static readonly string[] States = ["Break", "Flow", "Bind"];

    // A quick read of how good a spell is for its caster this round: the HP swing, plus shield, mana and effects.
    private static double Score(string myClass, CombatAction mine, CombatPlayerState me, string theirClass, CombatAction theirs, CombatPlayerState them)
    {
        var r = CombatEngine.Resolve(myClass, mine with { State = "Flow" }, me, theirClass, theirs with { State = "Flow" }, them);
        var fx = r.PlayerB.Fx;
        var own = r.PlayerA.Fx;
        return (them.Hp - r.PlayerB.Hp) - (me.Hp - r.PlayerA.Hp) + 0.6 * r.PlayerA.Shield + 0.8 * (r.PlayerA.Mana - me.Mana)
            + 1.5 * fx.Burn + 1.5 * fx.Chill + 2 * fx.Frozen + 0.8 * fx.Mark + 1.2 * fx.Hex + 0.5 * fx.Wither + 0.9 * fx.Seed
            + 1.5 * own.Regen + (own.EchoRune is not null ? 2.5 : 0) + own.Momentum;
    }

    private static double PlayDuel(string classA, string classB, Random random, out int turns)
    {
        var classes = new[] { classA, classB };
        var states = new[] { new CombatPlayerState(30, 0, CombatEngine.StartMana), new CombatPlayerState(30, 0, CombatEngine.StartMana) };
        for (turns = 1; turns <= 40; turns++)
        {
            var rolls = new[] { (Rune: CombatEngine.RollRune(classA, null, random), Form: CombatEngine.RollForm(random)), (Rune: CombatEngine.RollRune(classB, null, random), Form: CombatEngine.RollForm(random)) };
            var actions = new CombatAction[2];
            for (var i = 0; i < 2; i++)
            {
                var o = 1 - i;
                var me = states[i];
                var theirs = new CombatAction(rolls[o].Rune, rolls[o].Form, "Flow");
                double Value(string form) => Score(classes[i], new(rolls[i].Rune, form, "Flow"), me, classes[o], theirs, states[o]);
                var form = rolls[i].Form;
                var frozen = me.Fx.Frozen > 0;
                if (!frozen && classes[i] == "Fateweaver")
                    form = new[] { CombatEngine.ShiftForm(form, -1), form, CombatEngine.ShiftForm(form, 1) }.MaxBy(Value)!;
                if (!frozen && me.Mana >= 3)
                {
                    var best = CombatEngine.GetForms().MaxBy(Value)!;
                    if (Value(best) - Value(form) > 2.5) { form = best; states[i] = me with { Mana = me.Mana - CombatEngine.FormPickCost }; }
                }
                var state = random.NextDouble() < 0.6 ? CombatEngine.GetFormState(form) : States[random.Next(3)];
                actions[i] = new CombatAction(rolls[i].Rune, form, state);
            }
            var result = CombatEngine.Resolve(classA, actions[0], states[0], classB, actions[1], states[1]);
            states = [result.PlayerA, result.PlayerB];
            if (result.IsDraw) return 0.5;
            if (result.Winner == "A") return 1;
            if (result.Winner == "B") return 0;
        }
        return 0.5;
    }

    [Fact]
    public void Every_class_wins_about_half_its_duels()
    {
        const int games = 1500;
        var random = new Random(20261129);
        var classes = CombatEngine.GetClasses().ToArray();
        var score = classes.ToDictionary(c => c, _ => 0.0);
        var played = classes.ToDictionary(c => c, _ => 0);
        foreach (var a in classes)
        {
            var line = $"{a,-12}";
            foreach (var b in classes)
            {
                if (a == b) { line += "   –  "; continue; }
                double wins = 0;
                var totalTurns = 0;
                for (var g = 0; g < games; g++)
                {
                    // Swap sides every other game so being Mage A is no advantage.
                    double w;
                    int turns;
                    if (g % 2 == 0) w = PlayDuel(a, b, random, out turns);
                    else w = 1 - PlayDuel(b, a, random, out turns);
                    wins += w;
                    totalTurns += turns;
                }
                score[a] += wins; played[a] += games;
                line += $" {wins / games,5:P0} ({(double)totalTurns / games:F1} rounds)";
                // No single matchup may be lopsided.
                Assert.InRange(wins / games, 0.43, 0.57);
            }
            output.WriteLine(line);
        }
        foreach (var c in classes)
        {
            var rate = score[c] / played[c];
            output.WriteLine($"{c}: {rate:P1} vs the field");
            Assert.InRange(rate, 0.47, 0.53);
        }
    }
}
