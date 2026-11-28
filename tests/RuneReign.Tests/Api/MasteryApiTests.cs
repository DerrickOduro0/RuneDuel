using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RuneReign.Api;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class MasteryApiTests(ApiFactory api)
{
    // A friend duel ended at once by the guest giving up, so the host wins.
    private async Task<(TestPlayer Host, TestPlayer Guest, Guid MatchId)> FinishedFriendDuel(string hostClass = "Frostwarden")
    {
        var host = await api.NewPlayer(hostClass);
        var guest = await api.NewPlayer("Flamecaller");
        var code = (await host.PostOk("/api/v1/challenges")).GetProperty("code").GetString();
        var matchId = (await guest.PostOk("/api/v1/challenges/join", new { code })).GetProperty("matchId").GetGuid();
        await guest.PostOk($"/api/v1/combat/{matchId}/give-up");
        return (host, guest, matchId);
    }

    private async Task<int> MasteryXp(Guid playerId, string className)
    {
        var xp = 0;
        await api.Db(async db => xp = (await db.PlayerMasteries.SingleOrDefaultAsync(x => x.PlayerId == playerId && x.ClassName == className))?.Xp ?? 0);
        return xp;
    }

    private static JsonElement Track(JsonElement mastery, string className) =>
        mastery.GetProperty("tracks").EnumerateArray().Single(x => x.GetProperty("className").GetString() == className);

    [Fact]
    public async Task PvpDuelGivesMasteryForTheClassPlayed_WinnerMore()
    {
        var (host, guest, matchId) = await FinishedFriendDuel();

        var hostXp = await MasteryXp(await host.Id(), "Frostwarden");
        var guestXp = await MasteryXp(await guest.Id(), "Flamecaller");
        Assert.Equal(Mastery.Settings.MasteryWinXp, hostXp);
        Assert.Equal(Mastery.Settings.MasteryLossXp, guestXp);
        Assert.True(hostXp > guestXp);

        var result = (await host.GetOk($"/api/v1/combat/{matchId}")).GetProperty("result");
        Assert.Equal(hostXp, result.GetProperty("masteryXp").GetInt32());

        var profile = await host.GetOk("/api/v1/me/profile");
        var own = Track(profile.GetProperty("mastery"), "Frostwarden");
        Assert.False(own.GetProperty("locked").GetBoolean());
        Assert.Equal(hostXp, own.GetProperty("totalXp").GetInt32());
        Assert.True(Track(profile.GetProperty("mastery"), "Gravebound").GetProperty("locked").GetBoolean());
        Assert.Equal(4, (await host.GetOk("/api/v1/realm")).GetProperty("mastery").GetProperty("tracks").GetArrayLength());
    }

    [Fact]
    public async Task ShadeDuelGivesNoMastery()
    {
        var p = await api.NewPlayer("Fateweaver");
        var matchId = (await p.PostOk("/api/v1/shade/start", new { difficulty = "easy" })).GetProperty("matchId").GetGuid();
        await p.PostOk($"/api/v1/combat/{matchId}/give-up");

        Assert.Equal(0, await MasteryXp(await p.Id(), "Fateweaver"));
        Assert.Equal(0, (await p.GetOk($"/api/v1/combat/{matchId}")).GetProperty("result").GetProperty("masteryXp").GetInt32());
    }

    [Fact]
    public async Task CrossingMasteryLevelsPaysCoinsTitleAndFrame()
    {
        var host = await api.NewPlayer("Gravebound");
        var hostId = await host.Id();
        // One win short of max mastery: 4,500 XP reaches level 10, so a win (40) from 4,470 crosses it.
        await api.Db(async db =>
        {
            db.PlayerMasteries.Add(new PlayerMastery { PlayerId = hostId, ClassName = "Gravebound", Xp = 4500 - 30 });
            await Task.CompletedTask;
        });
        var coinsBefore = 0;
        await api.Db(async db => coinsBefore = (await db.Players.FindAsync(hostId))!.Coins);

        var guest = await api.NewPlayer("Flamecaller");
        var code = (await host.PostOk("/api/v1/challenges")).GetProperty("code").GetString();
        var matchId = (await guest.PostOk("/api/v1/challenges/join", new { code })).GetProperty("matchId").GetGuid();
        await guest.PostOk($"/api/v1/combat/{matchId}/give-up");

        var levelUp = (await host.GetOk($"/api/v1/combat/{matchId}")).GetProperty("result").GetProperty("masteryLevelUp");
        Assert.Equal(10, levelUp.GetProperty("level").GetInt32());
        Assert.Equal("Gravebound Grandmaster", levelUp.GetProperty("title").GetString());
        Assert.Equal("frame-mastery-gravebound", levelUp.GetProperty("frameKey").GetString());
        Assert.Equal(10 * Mastery.Settings.MasteryLevelCoins, levelUp.GetProperty("coins").GetInt32());

        // The account level-up (if any) also pays coins, so only check the mastery part is included.
        var coinsAfter = 0;
        await api.Db(async db => coinsAfter = (await db.Players.FindAsync(hostId))!.Coins);
        Assert.True(coinsAfter - coinsBefore >= 10 * Mastery.Settings.MasteryLevelCoins);

        var mastery = (await host.GetOk("/api/v1/me/profile")).GetProperty("mastery");
        Assert.Equal("Gravebound Grandmaster", mastery.GetProperty("title").GetString());
        var track = Track(mastery, "Gravebound");
        Assert.True(track.GetProperty("maxLevel").GetBoolean());
        Assert.Equal("frame-mastery-gravebound", track.GetProperty("frameKey").GetString());
    }

    [Fact]
    public async Task SmallWinOnlyMovesXpWithoutALevelUp()
    {
        var (host, _, matchId) = await FinishedFriendDuel("Fateweaver");
        Assert.Equal(JsonValueKind.Null, (await host.GetOk($"/api/v1/combat/{matchId}")).GetProperty("result").GetProperty("masteryLevelUp").ValueKind);
    }

    [Fact]
    public async Task WheelPaysSeasonRewardsByLeagueAndOnlyOnce()
    {
        await api.Setting("SeasonRewardMinMatches", "5");
        var top = await api.NewPlayer();
        var low = await api.NewPlayer();
        var idle = await api.NewPlayer();
        Guid topId = await top.Id(), lowId = await low.Id(), idleId = await idle.Id();
        await api.Db(async db =>
        {
            var t = (await db.Players.FindAsync(topId))!; t.League = 1; t.SeasonMatches = 12;
            var l = (await db.Players.FindAsync(lowId))!; l.League = 10; l.SeasonMatches = 5;
            var i = (await db.Players.FindAsync(idleId))!; i.League = 1; i.SeasonMatches = 4;
        });
        var before = new Dictionary<Guid, (int Coins, int Gems)>();
        await api.Db(async db =>
        {
            foreach (var id in new[] { topId, lowId, idleId }) { var p = (await db.Players.FindAsync(id))!; before[id] = (p.Coins, p.Gems); }
        });

        await top.PostOk("/api/v1/test/wheel");

        var season = RuneReign.Domain.LeagueEngine.SeasonKey(DateTime.UtcNow);
        var s = Mastery.Settings;
        await api.Db(async db =>
        {
            var t = (await db.Players.FindAsync(topId))!;
            var l = (await db.Players.FindAsync(lowId))!;
            var i = (await db.Players.FindAsync(idleId))!;
            Assert.Equal(before[topId].Coins + 10 * s.SeasonRewardCoins, t.Coins);
            Assert.Equal(before[topId].Gems + 10 * s.SeasonRewardGems, t.Gems);
            Assert.Equal(before[lowId].Coins + s.SeasonRewardCoins, l.Coins);
            Assert.Equal(before[idleId], (i.Coins, i.Gems));

            var reward = await db.SeasonRewards.SingleAsync(x => x.PlayerId == topId && x.Season == season);
            Assert.Equal(1, reward.League);
            Assert.Equal($"season-{season}-league-1", reward.BadgeKey);
            Assert.False(await db.SeasonRewards.AnyAsync(x => x.PlayerId == idleId));
            Assert.Equal(1, await db.PlayerMessages.CountAsync(x => x.PlayerId == topId && x.Subject == $"Season {season} rewards"));

            // Make the top player look eligible again, then turn the Wheel for the same season a second time.
            t.SeasonMatches = 20;
        });
        await top.PostOk("/api/v1/test/wheel");

        await api.Db(async db =>
        {
            var t = (await db.Players.FindAsync(topId))!;
            Assert.Equal(before[topId].Coins + 10 * s.SeasonRewardCoins, t.Coins);
            Assert.Equal(1, await db.SeasonRewards.CountAsync(x => x.PlayerId == topId && x.Season == season));
            Assert.Equal(1, await db.PlayerMessages.CountAsync(x => x.PlayerId == topId && x.Subject == $"Season {season} rewards"));
        });

        var badges = (await top.GetOk("/api/v1/me/profile")).GetProperty("seasonBadges");
        Assert.Equal(1, badges.GetArrayLength());
    }
}
