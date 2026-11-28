using RuneReign.Domain;
using Xunit;

namespace RuneReign.Tests;

public class GauntletTests
{
    [Fact]
    public void Floors_are_numbered_in_order_and_get_harder()
    {
        var rank = new Dictionary<string, int> { [ShadeBot.Easy] = 0, [ShadeBot.Hard] = 1, [ShadeBot.Master] = 2 };
        for (var i = 0; i < Gauntlet.FloorCount; i++)
        {
            var floor = Gauntlet.Floors[i];
            Assert.Equal(i + 1, floor.Number);
            Assert.True(floor.RewardCoins > 0);
            Assert.False(string.IsNullOrWhiteSpace(floor.Modifier));
            if (i == 0) continue;
            var previous = Gauntlet.Floors[i - 1];
            Assert.True(rank[floor.Difficulty] >= rank[previous.Difficulty], $"floor {floor.Number} is easier than {previous.Number}");
            Assert.True(floor.RewardCoins > previous.RewardCoins, $"floor {floor.Number} pays less than {previous.Number}");
        }
        Assert.Equal(ShadeBot.Master, Gauntlet.Floors[^1].Difficulty);
    }

    [Fact]
    public void Hp_carries_over_heals_between_floors_and_never_passes_the_cap()
    {
        Assert.Equal(20, Gauntlet.HpAfterWin(20 - Gauntlet.HealBetweenFloors));
        Assert.Equal(Gauntlet.MaxHp, Gauntlet.HpAfterWin(29));
        Assert.Equal(1 + Gauntlet.HealBetweenFloors, Gauntlet.HpAfterWin(1));
    }

    [Fact]
    public void Floor_penalties_take_hp_but_leave_enough_to_fight()
    {
        var bloodPrice = Gauntlet.Floors.First(x => x.PlayerHpPenalty > 0);
        Assert.Equal(20 - bloodPrice.PlayerHpPenalty, Gauntlet.StartHp(20, bloodPrice));
        Assert.Equal(Gauntlet.MinStartHp, Gauntlet.StartHp(Gauntlet.MinStartHp + 1, bloodPrice));
        // Already below the floor: the penalty does nothing more, and HP is never raised by it.
        Assert.Equal(3, Gauntlet.StartHp(3, bloodPrice));
        Assert.Equal(25, Gauntlet.StartHp(25, Gauntlet.Floor(1)));
    }
}

public class MasterShadeTests
{
    [Fact]
    public void Master_shapes_its_dice_to_commit_against_the_players_likely_state()
    {
        // The player shows Bolt (Break) and keeps declaring Break, so Bind wins. The Shade's Wave is Flow:
        // the Master switches to a Bind form; Hard does not shape for this.
        var pick = ShadeBot.Shape(ShadeBot.Master, "Wave", 5, 30, 30, "Bolt", ["Break", "Break"], []).PickForm;
        Assert.NotNull(pick);
        Assert.Equal("Bind", CombatEngine.GetFormState(pick!));
        Assert.Null(ShadeBot.Shape(ShadeBot.Hard, "Wave", 5, 30, 30, "Bolt", ["Break", "Break"], []).PickForm);
    }

    [Fact]
    public void Master_keeps_its_form_when_it_already_commits_to_the_counter()
    {
        Assert.Null(ShadeBot.Shape(ShadeBot.Master, "Ward", 5, 30, 30, "Bolt", ["Break", "Break"], []).PickForm);
    }

    [Fact]
    public void Master_saves_its_last_mana_when_the_read_is_weak()
    {
        // Only 2 mana and the player's state is a near coin flip: hold the mana.
        Assert.Null(ShadeBot.Shape(ShadeBot.Master, "Bolt", 2, 30, 30, "Wave", [], ["Flow"]).PickForm);
    }

    [Fact]
    public void Master_still_heals_and_finishes_like_hard()
    {
        Assert.Equal("Drain", ShadeBot.Shape(ShadeBot.Master, "Bolt", 3, 8, 30, "Bolt", [], []).PickForm);
        Assert.Equal("Nova", ShadeBot.Shape(ShadeBot.Master, "Wave", 2, 20, 9, "Bolt", [], []).PickForm);
    }

    [Fact]
    public void Master_expects_the_player_to_answer_its_last_state()
    {
        // The Shade just played Break, so the player is expected to reach for Bind (which beats Break).
        var plain = ShadeBot.Predict("Surge", ["Flow"]);
        var read = ShadeBot.Predict("Surge", ["Flow"], ["Break"]);
        Assert.True(read["Bind"] > plain["Bind"]);
        Assert.Equal(1.0, read.Values.Sum(), 6);
    }

    [Fact]
    public void Master_is_less_random_than_hard()
    {
        int Off(string difficulty, int seed)
        {
            var random = new Random(seed);
            return Enumerable.Range(0, 2000).Count(_ => ShadeBot.Declare(difficulty, "Ward", "Bolt", ["Break", "Break"], random, ["Bind"]) != "Bind");
        }
        Assert.True(Off(ShadeBot.Master, 3) < Off(ShadeBot.Hard, 3));
    }

    [Fact]
    public void Master_is_not_a_practice_choice()
    {
        Assert.False(ShadeBot.IsDifficulty(ShadeBot.Master));
    }
}
