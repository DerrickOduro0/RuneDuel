using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RuneReign.Api;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class ObjectiveApiTests(ApiFactory api)
{
    private static JsonElement Objective(JsonElement realm, string key) =>
        realm.GetProperty("objectives").EnumerateArray().Single(x => x.GetProperty("key").GetString() == key);

    [Fact]
    public async Task RealmListsTheNewObjectivesWithRewardsAndResetTimes()
    {
        var realm = await (await api.NewPlayer()).GetOk("/api/v1/realm");

        var shade = Objective(realm, "daily-shade");
        Assert.Equal("mission", shade.GetProperty("kind").GetString());
        Assert.Equal(40, shade.GetProperty("rewardCoins").GetInt32());
        Assert.Equal("progress", shade.GetProperty("state").GetString());
        Assert.Equal("ready", Objective(realm, "daily-login").GetProperty("state").GetString());

        var resets = realm.GetProperty("objectiveResets");
        Assert.Equal(DateTime.UtcNow.Date.AddDays(1), resets.GetProperty("dailyUtc").GetDateTime().ToUniversalTime().Date);
        Assert.True(resets.GetProperty("seasonUtc").GetDateTime() > DateTime.UtcNow);
    }

    [Fact]
    public async Task ShadePracticeCountsForTheShadeMission()
    {
        var p = await api.NewPlayer();
        for (var i = 0; i < 2; i++)
        {
            var matchId = (await p.PostOk("/api/v1/shade/start", new { difficulty = "easy" })).GetProperty("matchId").GetGuid();
            await p.PostOk($"/api/v1/combat/{matchId}/give-up");
        }
        var shade = Objective(await p.GetOk("/api/v1/realm"), "daily-shade");
        Assert.Equal(2, shade.GetProperty("progress").GetInt32());
        Assert.Equal("ready", shade.GetProperty("state").GetString());
    }

    [Fact]
    public async Task ClaimAllPaysEveryReadyObjectiveOnceAndCountsTowardTheSweep()
    {
        var p = await api.NewPlayer();
        var id = await p.Id();
        await p.GetOk("/api/v1/realm");
        await api.Db(async db =>
        {
            var me = (await db.Players.FindAsync(id))!;
            me.Xp = 100_000; // well past level 10
            me.BestWinStreak = 3;
        });
        int coinsBefore = 0, gemsBefore = 0;
        await api.Db(async db => { var me = (await db.Players.FindAsync(id))!; coinsBefore = me.Coins; gemsBefore = me.Gems; });

        var realm = await p.PostOk("/api/v1/realm/objectives/claim-all");

        // daily-login 25, hot-streak 200 + 5, seasoned-mage 100 + 5, master-mage 250 + 10.
        await api.Db(async db =>
        {
            var me = (await db.Players.FindAsync(id))!;
            Assert.Equal(coinsBefore + 25 + 200 + 100 + 250, me.Coins);
            Assert.Equal(gemsBefore + 5 + 5 + 10, me.Gems);
            Assert.Equal(4, await db.ObjectiveClaims.CountAsync(x => x.PlayerId == id));
        });
        Assert.Contains("4 rewards claimed", realm.GetProperty("notice").GetString());
        foreach (var key in new[] { "daily-login", "hot-streak", "seasoned-mage", "master-mage" })
            Assert.Equal("claimed", Objective(realm, key).GetProperty("state").GetString());
        Assert.Equal(0, Objective(realm, "daily-sweep").GetProperty("progress").GetInt32());

        var again = await p.Post("/api/v1/realm/objectives/claim-all");
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task ClaimAllCanBeLimitedToOneKind()
    {
        var p = await api.NewPlayer();
        var id = await p.Id();
        await p.GetOk("/api/v1/realm");
        await api.Db(async db => { (await db.Players.FindAsync(id))!.BestWinStreak = 3; await Task.CompletedTask; });

        // No season quest is done yet, so quests alone have nothing to claim.
        Assert.Equal(HttpStatusCode.BadRequest, (await p.Post("/api/v1/realm/objectives/claim-all?kind=quest")).StatusCode);
        // Rewards: the daily login and the hot streak.
        await p.PostOk("/api/v1/realm/objectives/claim-all?kind=reward");
        await api.Db(async db => Assert.Equal(2, await db.ObjectiveClaims.CountAsync(x => x.PlayerId == id)));
    }
}
