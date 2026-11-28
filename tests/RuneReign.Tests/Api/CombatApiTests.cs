using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class CombatApiTests(ApiFactory api) : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await api.Setting("TurnSeconds", "45");
        await api.Setting("MissedTurnsForfeit", "3");
        // These tests check the timer as players see it when they ask; the background sweep would race them.
        await api.Setting("TurnSweepSeconds", "0");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // A friend duel: the quickest way to put two players at the table with no accept step.
    private async Task<(TestPlayer Host, TestPlayer Guest, Guid MatchId)> FriendDuel()
    {
        var host = await api.NewPlayer();
        var guest = await api.NewPlayer("Flamecaller");
        var code = (await host.PostOk("/api/v1/challenges")).GetProperty("code").GetString();
        var joined = await guest.PostOk("/api/v1/challenges/join", new { code });
        return (host, guest, joined.GetProperty("matchId").GetGuid());
    }

    private static async Task<JsonElement> Table(TestPlayer p, Guid matchId) => await p.GetOk($"/api/v1/combat/{matchId}");
    private static Task<HttpResponseMessage> Declare(TestPlayer p, Guid matchId, string state) => p.Post($"/api/v1/combat/{matchId}/action", new { state });

    // Pretends the current turn started long ago, so its timer has run out.
    private Task ExpireTurn(Guid matchId) =>
        api.Db(async db => (await db.CombatMatches.SingleAsync(x => x.Id == matchId)).TurnStartedUtc = DateTime.UtcNow.AddHours(-1));

    [Fact]
    public async Task BothPlayersDeclaringAtOnceAlwaysResolvesTheRound()
    {
        var (host, guest, matchId) = await FriendDuel();
        for (var round = 0; round < 25; round++)
        {
            var before = await Table(host, matchId);
            if (before.GetProperty("status").GetString() == "finished") (host, guest, matchId) = await FriendDuel();
            var turn = (await Table(host, matchId)).GetProperty("turn").GetInt32();

            var responses = await Task.WhenAll(Declare(host, matchId, "Bind"), Declare(guest, matchId, "Bind"));

            foreach (var response in responses) await ApiFactory.Ok(response);
            var after = await Table(host, matchId);
            Assert.True(after.GetProperty("turn").GetInt32() == turn + 1 || after.GetProperty("status").GetString() == "finished",
                $"round {round}: turn stayed at {turn}");
        }
    }

    [Fact]
    public async Task FreshTurnShowsTheTimer()
    {
        var (host, _, matchId) = await FriendDuel();
        var table = await Table(host, matchId);
        Assert.Equal(45, table.GetProperty("turnSeconds").GetInt32());
        Assert.InRange(table.GetProperty("turnSecondsLeft").GetInt32(), 43, 45);
    }

    [Fact]
    public async Task ExpiredTurnPicksForTheIdlePlayer()
    {
        var (host, guest, matchId) = await FriendDuel();
        await ApiFactory.Ok(await Declare(host, matchId, "Bind"));
        await ExpireTurn(matchId);

        var table = await Table(host, matchId);

        Assert.Equal(2, table.GetProperty("turn").GetInt32());
        Assert.Equal(0, table.GetProperty("myMissedTurns").GetInt32());
        Assert.Equal(1, (await Table(guest, matchId)).GetProperty("myMissedTurns").GetInt32());
    }

    [Fact]
    public async Task LateDeclarationStillCountsAndClearsTheMissedCount()
    {
        var (host, guest, matchId) = await FriendDuel();
        await ExpireTurn(matchId);
        await Table(host, matchId);                       // turn 1 resolves with both picked for
        Assert.Equal(1, (await Table(guest, matchId)).GetProperty("myMissedTurns").GetInt32());
        await ExpireTurn(matchId);

        var result = await ApiFactory.Ok(await Declare(guest, matchId, "Flow")); // late, before anyone polled

        Assert.Equal(3, result.GetProperty("turn").GetInt32());
        Assert.Equal(0, result.GetProperty("myMissedTurns").GetInt32());
    }

    [Fact]
    public async Task ThreeMissedTurnsInARowForfeits()
    {
        var (host, guest, matchId) = await FriendDuel();
        for (var turn = 0; turn < 3; turn++)
        {
            await ApiFactory.Ok(await Declare(host, matchId, "Break"));
            await ExpireTurn(matchId);
            await Table(host, matchId);
        }
        var table = await Table(host, matchId);
        Assert.Equal("finished", table.GetProperty("status").GetString());
        Assert.Equal("me", table.GetProperty("winner").GetString());
        Assert.Equal("opponent", (await Table(guest, matchId)).GetProperty("winner").GetString());
    }

    [Fact]
    public async Task TimerOffMeansNoTimer()
    {
        await api.Setting("TurnSeconds", "0");
        var (host, _, matchId) = await FriendDuel();
        await ExpireTurn(matchId);
        var table = await Table(host, matchId);
        Assert.Equal(JsonValueKind.Null, table.GetProperty("turnSecondsLeft").ValueKind);
        Assert.Equal(1, table.GetProperty("turn").GetInt32());
    }

    [Fact]
    public async Task ShadePracticeHasNoTimer()
    {
        var p = await api.NewPlayer();
        var start = await p.PostOk("/api/v1/shade/start", new { difficulty = "easy" });
        var matchId = start.GetProperty("matchId").GetGuid();
        await ExpireTurn(matchId);
        var table = await Table(p, matchId);
        Assert.Equal(JsonValueKind.Null, table.GetProperty("turnSecondsLeft").ValueKind);
        Assert.Equal(1, table.GetProperty("turn").GetInt32());
    }

    [Fact]
    public async Task BothPlayersAcceptingAtOnceStartsTheMatch()
    {
        var a = await api.NewPlayer();
        var b = await api.NewPlayer("Fateweaver");
        await a.PostOk("/api/v1/matchmaking/queue", new { mode = "casual" });
        await b.PostOk("/api/v1/matchmaking/queue", new { mode = "casual" });
        Assert.Equal("found", (await a.GetOk("/api/v1/matchmaking/status")).GetProperty("status").GetString());
        Assert.Equal("found", (await b.GetOk("/api/v1/matchmaking/status")).GetProperty("status").GetString());

        foreach (var response in await Task.WhenAll(a.Post("/api/v1/matchmaking/accept"), b.Post("/api/v1/matchmaking/accept")))
            await ApiFactory.Ok(response);

        var status = await a.GetOk("/api/v1/matchmaking/status");
        Assert.Equal("ready", status.GetProperty("status").GetString());
        var matchId = status.GetProperty("matchId").GetGuid();
        await api.Db(async db => Assert.Null((await db.CombatMatches.SingleAsync(x => x.Id == matchId)).AcceptDeadlineUtc));
    }
}
