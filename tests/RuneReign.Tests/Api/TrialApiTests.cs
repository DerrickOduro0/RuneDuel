using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class TrialApiTests(ApiFactory api) : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await api.Setting("TrialOverride", "");
        await api.Setting("TrialBonusCoins", "40");
        await api.Setting("TrialBonusWins", "3");
    }

    // Leave the rotation as it was for the other API tests.
    public Task DisposeAsync() => api.Setting("TrialOverride", "");

    // Two players queue for the trial, are paired, and both press Enter Match.
    private static async Task<Guid> TrialDuel(TestPlayer a, TestPlayer b)
    {
        await a.PostOk("/api/v1/matchmaking/queue", new { mode = "trial" });
        await b.PostOk("/api/v1/matchmaking/queue", new { mode = "trial" });
        Assert.Equal("found", (await a.GetOk("/api/v1/matchmaking/status")).GetProperty("status").GetString());
        await a.PostOk("/api/v1/matchmaking/accept");
        await b.PostOk("/api/v1/matchmaking/accept");
        var status = await a.GetOk("/api/v1/matchmaking/status");
        Assert.Equal("ready", status.GetProperty("status").GetString());
        Assert.Equal("trial", status.GetProperty("mode").GetString());
        return status.GetProperty("matchId").GetGuid();
    }

    private async Task<(string? Key, string Mode)> StoredTrial(Guid matchId)
    {
        (string? Key, string Mode) stored = default;
        await api.Db(async db =>
        {
            var match = await db.CombatMatches.AsNoTracking().SingleAsync(x => x.Id == matchId);
            stored = (match.TrialKey, match.Mode);
        });
        return stored;
    }

    [Fact]
    public async Task TrialDuelStoresItsTrialAndKeepsItAfterTheRotation()
    {
        await api.Setting("TrialOverride", "glass-mages");
        var a = await api.NewPlayer();
        var b = await api.NewPlayer("Flamecaller");
        var matchId = await TrialDuel(a, b);

        Assert.Equal(("glass-mages", "trial"), await StoredTrial(matchId));
        var table = await a.GetOk($"/api/v1/combat/{matchId}");
        Assert.Equal("glass-mages", table.GetProperty("trial").GetProperty("key").GetString());
        Assert.Equal(20, table.GetProperty("myHp").GetInt32());
        Assert.Equal(20, table.GetProperty("opponentHp").GetInt32());

        // The week turns over mid-duel: the duel keeps Glass Mages.
        await api.Setting("TrialOverride", "double-mana");
        await a.PostOk($"/api/v1/combat/{matchId}/action", new { state = "Bind" });
        await b.PostOk($"/api/v1/combat/{matchId}/action", new { state = "Bind" });
        table = await a.GetOk($"/api/v1/combat/{matchId}");
        Assert.Equal(2, table.GetProperty("turn").GetInt32());
        Assert.Equal("glass-mages", table.GetProperty("trial").GetProperty("key").GetString());
        Assert.Equal(("glass-mages", "trial"), await StoredTrial(matchId));
        Assert.True(table.GetProperty("myHp").GetInt32() <= 20);
        await a.PostOk($"/api/v1/combat/{matchId}/give-up");
    }

    [Fact]
    public async Task DoubleManaStartsBothMagesWithMoreMana()
    {
        await api.Setting("TrialOverride", "double-mana");
        var a = await api.NewPlayer();
        var b = await api.NewPlayer("Fateweaver");
        var matchId = await TrialDuel(a, b);
        var table = await a.GetOk($"/api/v1/combat/{matchId}");
        Assert.Equal(CombatEngine.StartMana + 2, table.GetProperty("myMana").GetInt32());
        await a.PostOk($"/api/v1/combat/{matchId}/give-up");
    }

    [Fact]
    public async Task WildRunesMakesTheRuneRerollFree()
    {
        await api.Setting("TrialOverride", "wild-runes");
        var a = await api.NewPlayer();
        var b = await api.NewPlayer();
        var matchId = await TrialDuel(a, b);
        var before = await a.GetOk($"/api/v1/combat/{matchId}");
        Assert.Equal(0, before.GetProperty("rerollManaCost").GetInt32());
        var after = await a.PostOk($"/api/v1/combat/{matchId}/shape", new { kind = "reroll" });
        Assert.Equal(before.GetProperty("myMana").GetInt32(), after.GetProperty("myMana").GetInt32());
        Assert.True(after.GetProperty("myDice").GetProperty("rerolled").GetBoolean());
        await a.PostOk($"/api/v1/combat/{matchId}/give-up");
    }

    [Fact]
    public async Task AdminOverridePicksTheTrialAndRejectsUnknownKeys()
    {
        var admin = await api.NewPlayer();
        await api.Db(async db => (await db.Players.SingleAsync(x => x.Username == admin.Username)).IsAdmin = true);

        await ApiFactory.Ok(await admin.Put("/api/v1/admin/settings/TrialOverride", new { value = "no-shields" }));
        var content = await admin.GetOk("/api/v1/content");
        Assert.Equal("no-shields", content.GetProperty("trial").GetProperty("key").GetString());
        Assert.True(content.GetProperty("trial").GetProperty("overridden").GetBoolean());
        var card = content.GetProperty("arenaModes").EnumerateArray().Single(x => x.GetProperty("key").GetString() == "trial");
        Assert.Contains("No Shields", card.GetProperty("description").GetString());
        Assert.True(content.GetProperty("trial").GetProperty("rotatesInSeconds").GetInt32() is > 0 and <= 7 * 24 * 3600);

        var bad = await admin.Put("/api/v1/admin/settings/TrialOverride", new { value = "free-wins" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        // Clearing it goes back to the ISO-week rotation.
        await ApiFactory.Ok(await admin.Put("/api/v1/admin/settings/TrialOverride", new { value = "" }));
        content = await admin.GetOk("/api/v1/content");
        Assert.Equal(WeeklyTrials.ForWeek(DateTime.UtcNow).Key, content.GetProperty("trial").GetProperty("key").GetString());
        Assert.False(content.GetProperty("trial").GetProperty("overridden").GetBoolean());
    }

    [Fact]
    public async Task TrialDuelsChangeNoLeagueAndPayTheWeeklyBonusThreeTimes()
    {
        var winner = await api.NewPlayer();
        var loser = await api.NewPlayer("Gravebound");
        var winnerId = await winner.Id();
        var loserId = await loser.Id();
        (int League, int Points, int Rating, int Season)[] before = new (int, int, int, int)[2];
        await api.Db(async db =>
        {
            var players = await db.Players.AsNoTracking().Where(x => x.Id == winnerId || x.Id == loserId).ToListAsync();
            before = players.OrderBy(x => x.Id == winnerId ? 0 : 1).Select(x => (x.League, x.Points, x.SkillRating, x.SeasonMatches)).ToArray();
        });

        var coins = new List<int>();
        for (var i = 0; i < 4; i++)
        {
            var matchId = await TrialDuel(winner, loser);
            var finished = await loser.PostOk($"/api/v1/combat/{matchId}/give-up");
            Assert.Equal("opponent", finished.GetProperty("winner").GetString());
            Assert.Equal(0, finished.GetProperty("result").GetProperty("pointsDelta").GetInt32());
            Assert.Equal(10, finished.GetProperty("result").GetProperty("coins").GetInt32());
            coins.Add((await winner.GetOk($"/api/v1/combat/{matchId}")).GetProperty("result").GetProperty("coins").GetInt32());
        }
        // Casual pay (30) plus 40 for the first three trial wins of the week.
        Assert.Equal([70, 70, 70, 30], coins);

        await api.Db(async db =>
        {
            var players = await db.Players.AsNoTracking().Where(x => x.Id == winnerId || x.Id == loserId).ToListAsync();
            var after = players.OrderBy(x => x.Id == winnerId ? 0 : 1).Select(x => (x.League, x.Points, x.SkillRating, x.SeasonMatches)).ToArray();
            Assert.Equal(before, after);
        });
    }

    [Fact]
    public async Task UnknownQueueModeIsRejected()
    {
        var p = await api.NewPlayer();
        var response = await p.Post("/api/v1/matchmaking/queue", new { mode = "chaos" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
