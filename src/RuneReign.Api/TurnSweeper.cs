using Microsoft.EntityFrameworkCore;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

// The turn timer used to resolve only when a player's browser asked for the table. With live updates the browsers ask
// rarely, so this sweep plays expired PvP turns itself every TurnSweepSeconds and pushes the result to both players.
// It also cancels found matches whose Enter Match window ran out, for the same reason.
// The sweep takes each match's lock, so it never races a player's own request. One server instance is assumed,
// as it is for MatchLocks.
public sealed class TurnSweeper(IServiceScopeFactory scopeFactory, GameEvents events, ILogger<TurnSweeper> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            // Read every time, so an admin can change or switch off the sweep without a restart.
            var every = LiveConfig.Server?.TurnSweepSeconds ?? 0;
            if (every > 0)
            {
                try
                {
                    await SweepOnce(scopeFactory, events, stoppingToken);
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    log.LogError(error, "Turn sweep failed.");
                }
            }
            await Task.Delay(TimeSpan.FromSeconds(every > 0 ? every : 1), stoppingToken);
        }
    }

    // Returns how many duels moved on.
    public static async Task<int> SweepOnce(IServiceScopeFactory scopeFactory, GameEvents events, CancellationToken cancel = default)
    {
        var rules = LiveConfig.Rules;
        var server = LiveConfig.Server;
        var moved = 0;
        if (server.TurnSeconds > 0)
        {
            // The same deadline TurnSecondsLeft uses, so the sweep never plays a turn a player could still answer.
            var cutoff = DateTime.UtcNow.AddSeconds(-(server.TurnSeconds + server.AcceptGraceSeconds));
            List<Guid> due;
            await using (var scope = scopeFactory.CreateAsyncScope())
            {
                due = await scope.ServiceProvider.GetRequiredService<RuneDbContext>().CombatMatches
                    .Where(x => x.CompletedAtUtc == null && x.ShadeDifficulty == null && x.AcceptDeadlineUtc == null
                        && x.TurnStartedUtc != null && x.TurnStartedUtc < cutoff)
                    .Select(x => x.Id).ToListAsync(cancel);
            }
            foreach (var matchId in due)
            {
                using var _ = await MatchLocks.Acquire(matchId, cancel);
                // A fresh context per duel, read after taking the lock, so it sees whatever a player saved just before.
                await using var scope = scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<RuneDbContext>();
                var match = await db.CombatMatches.FindAsync([matchId], cancel);
                if (match is null || match.CompletedAtUtc is not null) continue;
                var turn = match.Turn;
                await ApplyTurnTimer(db, match, rules, server);
                await db.SaveChangesAsync(cancel);
                if (match.Turn == turn && match.CompletedAtUtc is null) continue;
                moved++;
                await events.Combat(match);
            }
        }

        // Draft ban phases whose time ran out: pick the missing bans and start the duel, so nobody waits for a slow poll.
        var banCutoff = DateTime.UtcNow.AddSeconds(-server.AcceptGraceSeconds);
        List<Guid> bansDue;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            bansDue = await scope.ServiceProvider.GetRequiredService<RuneDbContext>().CombatMatches
                .Where(x => x.CompletedAtUtc == null && x.BanDeadlineUtc != null && x.BanDeadlineUtc < banCutoff)
                .Select(x => x.Id).ToListAsync(cancel);
        }
        foreach (var matchId in bansDue)
        {
            using var _ = await MatchLocks.Acquire(matchId, cancel);
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<RuneDbContext>();
            var match = await db.CombatMatches.FindAsync([matchId], cancel);
            if (match is null || match.CompletedAtUtc is not null || Drafts.Banning(match, server)) continue;
            await db.SaveChangesAsync(cancel);
            moved++;
            await events.Combat(match);
        }

        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var players = await ResolveExpiredPendingMatches(scope.ServiceProvider.GetRequiredService<RuneDbContext>(), server);
            if (players.Count > 0) await events.Matchmaking(players);
        }
        return moved;
    }
}
