using RuneReign.Api;
using Xunit;

namespace RuneReign.Tests;

public sealed class MatchLockTests
{
    [Fact]
    public async Task SameMatchWaitsForTheFirstHolder()
    {
        var match = Guid.NewGuid();
        var first = await MatchLocks.Acquire(match);
        var second = MatchLocks.Acquire(match);
        await Task.Delay(50);
        Assert.False(second.IsCompleted);
        first.Dispose();
        (await second.WaitAsync(TimeSpan.FromSeconds(2))).Dispose();
    }

    [Fact]
    public async Task DifferentMatchesDoNotBlockEachOther()
    {
        using var a = await MatchLocks.Acquire(Guid.NewGuid());
        using var b = await MatchLocks.Acquire(Guid.NewGuid()).WaitAsync(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task OnlyOneRequestAtATimeChangesAMatch()
    {
        var match = Guid.NewGuid();
        var inside = 0;
        var most = 0;
        await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
        {
            using var held = await MatchLocks.Acquire(match);
            var now = Interlocked.Increment(ref inside);
            most = Math.Max(most, now);
            await Task.Delay(2);
            Interlocked.Decrement(ref inside);
        }));
        Assert.Equal(1, most);
    }

    [Fact]
    public async Task CancelledWaitDoesNotLeaveTheLockBehind()
    {
        var match = Guid.NewGuid();
        var first = await MatchLocks.Acquire(match);
        using var cancel = new CancellationTokenSource(20);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => MatchLocks.Acquire(match, cancel.Token));
        first.Dispose();
        // The lock is free again straight away.
        (await MatchLocks.Acquire(match).WaitAsync(TimeSpan.FromSeconds(2))).Dispose();
    }
}
