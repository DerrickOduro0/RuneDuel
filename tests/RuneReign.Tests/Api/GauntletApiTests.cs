using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RuneReign.Api;
using RuneReign.Domain;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class GauntletApiTests(ApiFactory api)
{
    // An attacking rune with no heal or shield for each class, so a rigged turn always plays out the same way.
    private static readonly Dictionary<string, string> PlainRune = new()
    {
        ["Flamecaller"] = "Kenaz", ["Frostwarden"] = "Isa", ["Fateweaver"] = "Perthro", ["Gravebound"] = "Jera"
    };

    private static async Task<Guid> Start(TestPlayer p) => (await p.PostOk("/api/v1/gauntlet/start")).GetProperty("matchId").GetGuid();
    private static async Task<Guid> Continue(TestPlayer p) => (await p.PostOk("/api/v1/gauntlet/continue")).GetProperty("matchId").GetGuid();
    private static Task<JsonElement> State(TestPlayer p) => p.GetOk("/api/v1/gauntlet");
    private static Task<JsonElement> Declare(TestPlayer p, Guid matchId) => p.PostOk($"/api/v1/combat/{matchId}/action", new { state = "Break" });

    private async Task<CombatMatch> Match(Guid matchId)
    {
        CombatMatch? match = null;
        await api.Db(async db => match = await db.CombatMatches.AsNoTracking().SingleAsync(x => x.Id == matchId));
        return match!;
    }

    // Leaves the Shade on 1 HP with no shield or healing, and gives the player a Wave (which ignores shield),
    // so the next declaration always wins the floor.
    private Task RigWin(Guid matchId) => api.Db(async db =>
    {
        var m = await db.CombatMatches.SingleAsync(x => x.Id == matchId);
        m.HpA = 30; m.HpB = 1; m.ShieldB = 0; m.BonusesB = "";
        m.RuneA = PlainRune[m.ClassA]; m.FormA = "Wave"; m.PendingFormA = null; m.PendingD8AdjustmentA = 0;
        m.RuneB = PlainRune[m.ClassB]; m.FormB = "Bolt"; m.PendingFormB = null; m.PendingD8AdjustmentB = 0;
    });

    // The reverse: the player is on 1 HP and the Shade's Wave cannot miss.
    private Task RigLoss(Guid matchId) => api.Db(async db =>
    {
        var m = await db.CombatMatches.SingleAsync(x => x.Id == matchId);
        m.HpA = 1; m.ShieldA = 0; m.HpB = 30; m.BonusesA = "";
        m.RuneA = PlainRune[m.ClassA]; m.FormA = "Bolt"; m.PendingFormA = null; m.PendingD8AdjustmentA = 0;
        m.RuneB = PlainRune[m.ClassB]; m.FormB = "Wave"; m.PendingFormB = null; m.PendingD8AdjustmentB = 0;
    });

    private async Task<JsonElement> WinFloor(TestPlayer p, Guid matchId)
    {
        await RigWin(matchId);
        var table = await Declare(p, matchId);
        Assert.Equal("finished", table.GetProperty("status").GetString());
        Assert.Equal("me", table.GetProperty("winner").GetString());
        return table;
    }

    private async Task<(int League, int Points, int Rating, int Matches)> Standing(TestPlayer p)
    {
        var id = await p.Id();
        (int, int, int, int) standing = default;
        await api.Db(async db =>
        {
            var x = await db.Players.AsNoTracking().SingleAsync(x => x.Id == id);
            standing = (x.League, x.Points, x.SkillRating, x.SeasonMatches);
        });
        return standing;
    }

    [Fact]
    public async Task GauntletShowsOnTheArena()
    {
        var content = await api.Anonymous().GetAsync("/api/v1/content");
        var modes = (await ApiFactory.Ok(content)).GetProperty("arenaModes").EnumerateArray().Select(x => x.GetProperty("key").GetString());
        Assert.Contains("gauntlet", modes);
    }

    [Fact]
    public async Task StartingPutsThePlayerOnFloorOneAtFullHp()
    {
        var p = await api.NewPlayer();
        var matchId = await Start(p);

        var state = await State(p);
        var run = state.GetProperty("run");
        Assert.Equal("active", run.GetProperty("status").GetString());
        Assert.Equal(1, run.GetProperty("floor").GetInt32());
        Assert.Equal(30, run.GetProperty("hp").GetInt32());
        Assert.Equal(matchId, run.GetProperty("matchId").GetGuid());
        Assert.Equal(Gauntlet.FloorCount, state.GetProperty("floors").GetArrayLength());
        var match = await Match(matchId);
        Assert.Equal(DuelMode.Gauntlet, match.Mode);
        Assert.Equal(ShadeBot.Easy, match.ShadeDifficulty);
        Assert.Equal(HttpStatusCode.Conflict, (await p.Post("/api/v1/gauntlet/start")).StatusCode);
    }

    [Fact]
    public async Task WinningAFloorAdvancesCarriesHpAndAppliesTheNextModifier()
    {
        var p = await api.NewPlayer();
        var first = await Start(p);
        await WinFloor(p, first);
        var hpLeft = (await Match(first)).HpA;

        var run = (await State(p)).GetProperty("run");
        Assert.Equal(2, run.GetProperty("floor").GetInt32());
        Assert.Equal(1, run.GetProperty("floorsCleared").GetInt32());
        Assert.Equal(Gauntlet.HpAfterWin(hpLeft), run.GetProperty("hp").GetInt32());
        Assert.False(run.GetProperty("inDuel").GetBoolean());

        var second = await Continue(p);
        var match = await Match(second);
        Assert.Equal(Gauntlet.StartHp(Gauntlet.HpAfterWin(hpLeft), Gauntlet.Floor(2)), match.HpA);
        Assert.Equal(Gauntlet.Floor(2).ShadeShield, match.ShieldB);
        // Continuing again reopens the same duel rather than starting another.
        Assert.Equal(second, await Continue(p));
    }

    [Fact]
    public async Task ClearingAFloorPaysCoinsAndMaterials()
    {
        var p = await api.NewPlayer();
        var id = await p.Id();
        var coinsBefore = (await p.GetOk("/api/v1/me")).GetProperty("coins").GetInt32();
        var table = await WinFloor(p, await Start(p));

        var floor = Gauntlet.Floor(1);
        var result = table.GetProperty("result");
        Assert.Equal(floor.RewardCoins, result.GetProperty("coins").GetInt32());
        var levelUpCoins = result.GetProperty("levelUp").ValueKind == JsonValueKind.Object ? result.GetProperty("levelUp").GetProperty("coins").GetInt32() : 0;
        Assert.Equal(coinsBefore + floor.RewardCoins + levelUpCoins, (await p.GetOk("/api/v1/me")).GetProperty("coins").GetInt32());

        var bag = new Dictionary<string, int>();
        await api.Db(async db => bag = await Materials.Bag(db, id));
        foreach (var stack in Materials.Parse(floor.RewardMaterials))
            Assert.Equal(stack.Count, bag.GetValueOrDefault(stack.Key));
        Assert.Equal(floor.RewardCoins, (await State(p)).GetProperty("run").GetProperty("coinsEarned").GetInt32());
    }

    [Fact]
    public async Task LosingAFloorEndsTheRunAndKeepsTheBestFloor()
    {
        var p = await api.NewPlayer();
        await WinFloor(p, await Start(p));
        var second = await Continue(p);
        await RigLoss(second);
        var table = await Declare(p, second);
        Assert.Equal("opponent", table.GetProperty("winner").GetString());

        var state = await State(p);
        Assert.Equal(JsonValueKind.Null, state.GetProperty("run").ValueKind);
        Assert.Equal("lost", state.GetProperty("lastRun").GetProperty("status").GetString());
        Assert.Equal(1, state.GetProperty("bestFloor").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await p.Post("/api/v1/gauntlet/continue")).StatusCode);
        // A new run starts again from floor 1.
        await Start(p);
        Assert.Equal(1, (await State(p)).GetProperty("run").GetProperty("floor").GetInt32());
    }

    [Fact]
    public async Task ForfeitingTheFloorDuelEndsTheRun()
    {
        var p = await api.NewPlayer();
        var matchId = await Start(p);
        await p.PostOk($"/api/v1/combat/{matchId}/give-up");
        Assert.Equal("lost", (await State(p)).GetProperty("lastRun").GetProperty("status").GetString());
    }

    [Fact]
    public async Task AbandoningForfeitsTheDuelAndEndsTheRun()
    {
        var p = await api.NewPlayer();
        var matchId = await Start(p);
        var state = await p.PostOk("/api/v1/gauntlet/abandon");
        Assert.Equal("abandoned", state.GetProperty("lastRun").GetProperty("status").GetString());
        Assert.NotNull((await Match(matchId)).CompletedAtUtc);
        Assert.False((await p.GetOk("/api/v1/combat/active")).GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task GauntletDuelsNeverChangeLeagueOrRating()
    {
        var p = await api.NewPlayer();
        var before = await Standing(p);
        var won = await WinFloor(p, await Start(p));
        var second = await Continue(p);
        await RigLoss(second);
        var lost = await Declare(p, second);

        Assert.Equal(before, await Standing(p));
        foreach (var table in new[] { won, lost })
        {
            Assert.Equal(0, table.GetProperty("result").GetProperty("pointsDelta").GetInt32());
            Assert.Equal(0, table.GetProperty("result").GetProperty("ratingDelta").GetInt32());
            Assert.Null(table.GetProperty("turnSecondsLeft").GetString());
        }
    }

    [Fact]
    public async Task AFullRunClimbsEveryFloorToTheEnd()
    {
        var p = await api.NewPlayer("Gravebound");
        var matchId = await Start(p);
        var coins = 0;
        for (var floor = 1; floor <= Gauntlet.FloorCount; floor++)
        {
            if (floor > 1) matchId = await Continue(p);
            var match = await Match(matchId);
            Assert.Equal(Gauntlet.Floor(floor).Difficulty, match.ShadeDifficulty);
            Assert.Equal($"The Shade · Floor {floor}", (await p.GetOk($"/api/v1/combat/{matchId}")).GetProperty("opponent").GetString());
            await WinFloor(p, matchId);
            coins += Gauntlet.Floor(floor).RewardCoins;
        }

        var state = await State(p);
        var last = state.GetProperty("lastRun");
        Assert.Equal("won", last.GetProperty("status").GetString());
        Assert.Equal(Gauntlet.FloorCount, last.GetProperty("floorsCleared").GetInt32());
        Assert.Equal(coins, last.GetProperty("coinsEarned").GetInt32());
        Assert.Equal(Gauntlet.FloorCount, state.GetProperty("bestFloor").GetInt32());
        Assert.Equal(1, state.GetProperty("runsWon").GetInt32());
    }
}
