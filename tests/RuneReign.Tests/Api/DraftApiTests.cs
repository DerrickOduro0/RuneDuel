using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RuneReign.Api;
using RuneReign.Domain;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class DraftApiTests(ApiFactory api) : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await api.Setting("TurnSeconds", "45");
        await api.Setting("MissedTurnsForfeit", "3");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // Two players queue Draft, both enter the match, and land in the ban phase.
    private async Task<(TestPlayer A, TestPlayer B, Guid MatchId)> DraftMatch()
    {
        var a = await api.NewPlayer("Frostwarden");
        var b = await api.NewPlayer("Flamecaller");
        await a.PostOk("/api/v1/matchmaking/queue", new { mode = "draft" });
        await b.PostOk("/api/v1/matchmaking/queue", new { mode = "draft" });
        Assert.Equal("found", (await a.GetOk("/api/v1/matchmaking/status")).GetProperty("status").GetString());
        await a.PostOk("/api/v1/matchmaking/accept");
        await b.PostOk("/api/v1/matchmaking/accept");
        var status = await a.GetOk("/api/v1/matchmaking/status");
        Assert.Equal("ready", status.GetProperty("status").GetString());
        Assert.Equal("draft", status.GetProperty("mode").GetString());
        return (a, b, status.GetProperty("matchId").GetGuid());
    }

    private static Task<JsonElement> Table(TestPlayer p, Guid matchId) => p.GetOk($"/api/v1/combat/{matchId}");
    private static Task<HttpResponseMessage> Ban(TestPlayer p, Guid matchId, string rune) => p.Post($"/api/v1/combat/{matchId}/ban", new { rune });
    private static string? Str(JsonElement e, string name) => e.GetProperty(name).ValueKind == JsonValueKind.Null ? null : e.GetProperty(name).GetString();

    [Fact]
    public async Task DraftIsAnArenaMode()
    {
        var content = await api.Anonymous().GetAsync("/api/v1/content");
        var modes = (await ApiFactory.Ok(content)).GetProperty("arenaModes").EnumerateArray().Select(x => x.GetProperty("key").GetString());
        Assert.Contains("draft", modes);
    }

    [Fact]
    public async Task BansStayHiddenUntilBothAreIn()
    {
        var (a, b, matchId) = await DraftMatch();
        var start = await Table(a, matchId);
        var draft = start.GetProperty("draft");
        Assert.Equal("ban", Str(draft, "phase"));
        Assert.Equal(6, draft.GetProperty("opponentRunes").GetArrayLength());
        // No dice and no turn timer during the ban phase, and no combat moves.
        Assert.Null(Str(start.GetProperty("myDice"), "rune"));
        Assert.Equal(JsonValueKind.Null, start.GetProperty("turnSecondsLeft").ValueKind);
        Assert.Equal(HttpStatusCode.Conflict, (await a.Post($"/api/v1/combat/{matchId}/action", new { state = "Break" })).StatusCode);

        var flame = CombatEngine.GetRunes("Flamecaller");
        var frost = CombatEngine.GetRunes("Frostwarden");
        // A rune from your own class is not a valid ban.
        Assert.Equal(HttpStatusCode.BadRequest, (await Ban(a, matchId, frost[0])).StatusCode);
        var afterA = await ApiFactory.Ok(await Ban(a, matchId, flame[2]));
        Assert.Equal(flame[2], Str(afterA.GetProperty("draft"), "myBan"));
        Assert.Equal(HttpStatusCode.BadRequest, (await Ban(a, matchId, flame[3])).StatusCode);

        // B can see that A has chosen, but not what.
        var bView = (await Table(b, matchId)).GetProperty("draft");
        Assert.Equal("ban", Str(bView, "phase"));
        Assert.True(bView.GetProperty("opponentLocked").GetBoolean());
        Assert.Null(Str(bView, "bannedFromMe"));
        Assert.DoesNotContain(flame[2], bView.GetRawText());

        var afterB = await ApiFactory.Ok(await Ban(b, matchId, frost[4]));
        Assert.Equal("done", Str(afterB.GetProperty("draft"), "phase"));
        Assert.Equal(flame[2], Str(afterB.GetProperty("draft"), "bannedFromMe"));
        var aView = await Table(a, matchId);
        Assert.Equal(frost[4], Str(aView.GetProperty("draft"), "bannedFromMe"));
        // Turn 1 starts now, with its full timer.
        Assert.NotNull(Str(aView.GetProperty("myDice"), "rune"));
        Assert.InRange(aView.GetProperty("turnSecondsLeft").GetInt32(), 43, 45);
        Assert.Equal(HttpStatusCode.Conflict, (await Ban(a, matchId, flame[1])).StatusCode);
    }

    [Fact]
    public async Task RunningOutOfTimePicksARandomBan()
    {
        var (a, b, matchId) = await DraftMatch();
        var flame = CombatEngine.GetRunes("Flamecaller");
        await ApiFactory.Ok(await Ban(a, matchId, flame[0]));
        await api.Db(async db => (await db.CombatMatches.SingleAsync(x => x.Id == matchId)).BanDeadlineUtc = DateTime.UtcNow.AddMinutes(-1));

        var aView = await Table(a, matchId);
        var draft = aView.GetProperty("draft");
        Assert.Equal("done", Str(draft, "phase"));
        Assert.Contains(Str(draft, "bannedFromMe"), CombatEngine.GetRunes("Frostwarden"));
        Assert.Equal(flame[0], Str((await Table(b, matchId)).GetProperty("draft"), "bannedFromMe"));
        Assert.Equal(1, aView.GetProperty("turn").GetInt32());
        Assert.InRange(aView.GetProperty("turnSecondsLeft").GetInt32(), 43, 45);
    }

    [Fact]
    public async Task BannedRunesNeverRoll()
    {
        var (a, b, matchId) = await DraftMatch();
        var flame = CombatEngine.GetRunes("Flamecaller");
        var frost = CombatEngine.GetRunes("Frostwarden");
        await ApiFactory.Ok(await Ban(a, matchId, flame[1]));
        await ApiFactory.Ok(await Ban(b, matchId, frost[3]));
        // Play turns until the duel ends, checking the dice on the table each turn. Five runes per die means the
        // used-rune rule cycles more than once over these turns, which is where a die could run out of faces.
        for (var turn = 0; turn < 40; turn++)
        {
            var table = await Table(a, matchId);
            if (table.GetProperty("status").GetString() == "finished") break;
            Assert.NotEqual(frost[3], Str(table.GetProperty("myDice"), "rune"));
            Assert.NotEqual(flame[1], Str(table.GetProperty("opponentDice"), "rune"));
            // Both mages are healed before every round, so unlucky dice cannot end the duel before the used-rune rule
            // has cycled. (Health is capped at 30 each round, so one big top-up at the start is not enough.)
            await api.Db(async db => { var m = await db.CombatMatches.SingleAsync(x => x.Id == matchId); m.HpA = 30; m.HpB = 30; });
            await a.PostOk($"/api/v1/combat/{matchId}/action", new { state = "Bind" });
            await b.PostOk($"/api/v1/combat/{matchId}/action", new { state = "Bind" });
        }

        await api.Db(async db =>
        {
            var rounds = await db.CombatRounds.Where(x => x.MatchId == matchId).ToListAsync();
            Assert.True(rounds.Count >= 6, $"only {rounds.Count} rounds were played");
            Assert.DoesNotContain(rounds, x => x.RuneA == frost[3] || x.RuneB == flame[1]);
        });
    }

    [Fact]
    public async Task DraftChangesNoLeagueOrRating()
    {
        var (a, b, matchId) = await DraftMatch();
        var aId = await a.Id();
        var bId = await b.Id();
        (int, int, int, int) before = default, beforeB = default;
        int coinsA = 0, coinsB = 0;
        await api.Db(async db =>
        {
            var pa = await db.Players.SingleAsync(x => x.Id == aId);
            var pb = await db.Players.SingleAsync(x => x.Id == bId);
            before = (pa.League, pa.Points, pa.SkillRating, pa.SeasonMatches);
            beforeB = (pb.League, pb.Points, pb.SkillRating, pb.SeasonMatches);
            coinsA = pa.Coins; coinsB = pb.Coins;
        });
        await ApiFactory.Ok(await Ban(a, matchId, CombatEngine.GetRunes("Flamecaller")[0]));
        await ApiFactory.Ok(await Ban(b, matchId, CombatEngine.GetRunes("Frostwarden")[0]));

        var done = await a.PostOk($"/api/v1/combat/{matchId}/give-up");

        Assert.Equal("finished", done.GetProperty("status").GetString());
        Assert.Equal(0, done.GetProperty("result").GetProperty("pointsDelta").GetInt32());
        Assert.Equal(0, done.GetProperty("result").GetProperty("ratingDelta").GetInt32());
        await api.Db(async db =>
        {
            var pa = await db.Players.SingleAsync(x => x.Id == aId);
            var pb = await db.Players.SingleAsync(x => x.Id == bId);
            Assert.Equal(before, (pa.League, pa.Points, pa.SkillRating, pa.SeasonMatches));
            Assert.Equal(beforeB, (pb.League, pb.Points, pb.SkillRating, pb.SeasonMatches));
            // Pays like casual: the winner gets the casual win coins, the loser the casual loss coins.
            // (Checked on the match, since a level-up from the duel's XP can add coins of its own.)
            var settings = await db.GameSettings.ToDictionaryAsync(x => x.Key, x => x.Value);
            var match = await db.CombatMatches.SingleAsync(x => x.Id == matchId);
            var (coinsOfA, coinsOfB) = match.PlayerAId == aId ? (match.CoinsA, match.CoinsB) : (match.CoinsB, match.CoinsA);
            Assert.Equal(int.Parse(settings["CasualWinCoins"]), coinsOfB);
            Assert.Equal(int.Parse(settings["CasualLossCoins"]), coinsOfA);
            Assert.True(pa.Coins >= coinsA + coinsOfA && pb.Coins >= coinsB + coinsOfB);
        });
    }
    [Fact]
    public async Task ServerClosesAnExpiredBanPhaseWithoutAnyoneAsking()
    {
        var (_, _, matchId) = await DraftMatch();
        await api.Db(async db => (await db.CombatMatches.SingleAsync(x => x.Id == matchId)).BanDeadlineUtc = DateTime.UtcNow.AddMinutes(-1));

        // The sweep the server runs every few seconds; called directly so the test does not wait on its clock.
        await TurnSweeper.SweepOnce(api.Services.GetRequiredService<IServiceScopeFactory>(), api.Services.GetRequiredService<GameEvents>());

        await api.Db(async db =>
        {
            var match = await db.CombatMatches.AsNoTracking().SingleAsync(x => x.Id == matchId);
            Assert.Null(match.BanDeadlineUtc);
            Assert.NotNull(match.BannedRuneA);
            Assert.NotNull(match.BannedRuneB);
            Assert.NotNull(match.RuneA);
            Assert.NotNull(match.TurnStartedUtc);
        });
    }
}
