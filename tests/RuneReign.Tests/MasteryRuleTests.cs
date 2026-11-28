using RuneReign.Api;
using Xunit;

namespace RuneReign.Tests;

public sealed class MasteryRuleTests
{
    [Theory]
    [InlineData(DuelMode.Ranked, null, true)]
    [InlineData(DuelMode.Casual, null, true)]
    [InlineData(DuelMode.Friend, null, true)]
    [InlineData(DuelMode.Draft, null, true)]
    [InlineData(DuelMode.Trial, null, true)]
    [InlineData(DuelMode.Gauntlet, "hard", false)]
    [InlineData(DuelMode.Casual, "easy", false)]
    [InlineData(DuelMode.Casual, "tutorial", false)]
    public void OnlyRealPvpCountsTowardMastery(string mode, string? shade, bool counts) =>
        Assert.Equal(counts, Mastery.Counts(new CombatMatch { Mode = mode, ShadeDifficulty = shade }));
}
