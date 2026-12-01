using RuneReign.Domain;
using Xunit;

namespace RuneReign.Tests;

public class TowerTests
{
    [Fact]
    public void SeedFloorsAreNumberedInOrderAndEndOnTheMasterShade()
    {
        for (var i = 0; i < Tower.Seed.Count; i++)
        {
            Assert.Equal(i + 1, Tower.Seed[i].Number);
            Assert.Contains(Tower.Seed[i].Difficulty, Tower.Difficulties);
            Assert.True(Tower.Seed[i].RewardCoins > 0);
        }
        Assert.Equal(ShadeBot.Master, Tower.Seed[^1].Difficulty);
        Assert.True(Tower.Seed.Count <= Tower.MaxFloors);
    }

    [Fact]
    public void StartHpTakesThePenaltyButNeverDropsBelowTheFloor()
    {
        Assert.Equal(Tower.MaxHp, Tower.StartHp(0));
        Assert.Equal(Tower.MaxHp - 5, Tower.StartHp(5));
        Assert.Equal(Tower.MinStartHp, Tower.StartHp(99));
    }

    [Fact]
    public void AFloorOpensOnceTheOneBelowIsCleared()
    {
        Assert.True(Tower.IsUnlocked(1, 0));
        Assert.False(Tower.IsUnlocked(2, 0));
        Assert.True(Tower.IsUnlocked(2, 1));
        Assert.True(Tower.IsUnlocked(1, 5));
        Assert.False(Tower.IsUnlocked(0, 5));
    }
}
