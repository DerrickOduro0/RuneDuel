using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RuneReign.Api;
using RuneReign.Domain;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class TowerApiTests(ApiFactory api)
{
    // An attacking rune with no heal or shield for each class, so a rigged turn always plays out the same way.
    private static readonly Dictionary<string, string> PlainRune = new()
    {
        ["Flamecaller"] = "Kenaz", ["Frostwarden"] = "Isa", ["Fateweaver"] = "Perthro", ["Gravebound"] = "Jera"
    };

    // No test builds this floor, so it always shows as coming soon.
    private const int UnbuiltFloor = 77;
    // The admin tests build and take down this floor.
    private const int BuilderFloor = 90;

    private static async Task<Guid> Start(TestPlayer p, int floor) => (await p.PostOk($"/api/v1/tower/floors/{floor}/start")).GetProperty("matchId").GetGuid();
    private static Task<JsonElement> State(TestPlayer p) => p.GetOk("/api/v1/tower");
    private static Task<JsonElement> Declare(TestPlayer p, Guid matchId) => p.PostOk($"/api/v1/combat/{matchId}/action", new { state = "Break" });
    private static JsonElement Floor(JsonElement state, int number) => state.GetProperty("floors")[number - 1];
    private static int Coins(JsonElement me) => me.GetProperty("coins").GetInt32();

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

    private async Task<JsonElement> WinFloor(TestPlayer p, int floor)
    {
        var matchId = await Start(p, floor);
        await RigWin(matchId);
        var table = await Declare(p, matchId);
        Assert.Equal("finished", table.GetProperty("status").GetString());
        Assert.Equal("me", table.GetProperty("winner").GetString());
        return table;
    }

    private async Task<JsonElement> LoseFloor(TestPlayer p, int floor)
    {
        var matchId = await Start(p, floor);
        await RigLoss(matchId);
        var table = await Declare(p, matchId);
        Assert.Equal("opponent", table.GetProperty("winner").GetString());
        return table;
    }

    // Coins the result paid beyond the floor's own reward (a level-up can pay a few).
    private static int LevelUpCoins(JsonElement table)
    {
        var levelUp = table.GetProperty("result").GetProperty("levelUp");
        return levelUp.ValueKind == JsonValueKind.Object ? levelUp.GetProperty("coins").GetInt32() : 0;
    }

    private async Task<TestPlayer> Admin()
    {
        var admin = await api.NewPlayer();
        await api.Db(async db => (await db.Players.SingleAsync(x => x.Username == admin.Username)).IsAdmin = true);
        return admin;
    }

    [Fact]
    public async Task TheTowerReplacesTheGauntletOnTheArena()
    {
        var content = await api.Anonymous().GetAsync("/api/v1/content");
        var modes = (await ApiFactory.Ok(content)).GetProperty("arenaModes").EnumerateArray().Select(x => x.GetProperty("key").GetString()).ToList();
        Assert.Contains("tower", modes);
        Assert.DoesNotContain("gauntlet", modes);
        var p = await api.NewPlayer();
        Assert.Equal(HttpStatusCode.NotFound, (await p.Post("/api/v1/gauntlet/start")).StatusCode);
    }

    [Fact]
    public async Task ANewPlayerSeesAHundredFloorsWithTheFirstOpen()
    {
        var state = await State(await api.NewPlayer());
        Assert.Equal(Tower.MaxFloors, state.GetProperty("floors").GetArrayLength());
        Assert.Equal(0, state.GetProperty("highestCleared").GetInt32());
        Assert.Equal(1, state.GetProperty("nextFloor").GetInt32());
        Assert.Equal("open", Floor(state, 1).GetProperty("state").GetString());
        Assert.Equal("locked", Floor(state, 2).GetProperty("state").GetString());
        Assert.Equal(Tower.Seed[0].Name, Floor(state, 1).GetProperty("floor").GetProperty("name").GetString());
        Assert.Equal("soon", Floor(state, UnbuiltFloor).GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, Floor(state, UnbuiltFloor).GetProperty("floor").ValueKind);
    }

    [Fact]
    public async Task StartingAFloorMakesAShadeDuelWithTheFloorsRules()
    {
        var p = await api.NewPlayer();
        Assert.Equal(HttpStatusCode.Forbidden, (await p.Post("/api/v1/tower/floors/2/start")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await p.Post($"/api/v1/tower/floors/{UnbuiltFloor}/start")).StatusCode);

        // Floor 2 (Mistward) starts the Shade behind a ward.
        await WinFloor(p, 1);
        var matchId = await Start(p, 2);
        var match = await Match(matchId);
        var seed = Tower.Seed[1];
        Assert.Equal(DuelMode.Tower, match.Mode);
        Assert.Equal(seed.Difficulty, match.ShadeDifficulty);
        Assert.Equal(seed.ShadeShield, match.ShieldB);
        Assert.Equal(Tower.StartHp(seed.PlayerHpPenalty), match.HpA);
        Assert.Equal("The Shade · Floor 2", (await p.GetOk($"/api/v1/combat/{matchId}")).GetProperty("opponent").GetString());

        // Starting the same floor again reopens the duel; another floor waits until it is over.
        Assert.Equal(matchId, await Start(p, 2));
        Assert.Equal(HttpStatusCode.Conflict, (await p.Post("/api/v1/tower/floors/1/start")).StatusCode);
        var state = await State(p);
        Assert.Equal(matchId, state.GetProperty("activeMatchId").GetGuid());
        Assert.Equal(2, state.GetProperty("activeFloor").GetInt32());
    }

    [Fact]
    public async Task FirstClearPaysOnceAndOpensTheNextFloor()
    {
        var p = await api.NewPlayer();
        var id = await p.Id();
        var seed = Tower.Seed[0];
        var coinsBefore = Coins(await p.GetOk("/api/v1/me"));

        var first = await WinFloor(p, 1);
        Assert.Equal(seed.RewardCoins, first.GetProperty("result").GetProperty("coins").GetInt32());
        var coinsAfterFirst = Coins(await p.GetOk("/api/v1/me"));
        Assert.Equal(coinsBefore + seed.RewardCoins + LevelUpCoins(first), coinsAfterFirst);
        var bag = new Dictionary<string, int>();
        await api.Db(async db => bag = await Materials.Bag(db, id));
        foreach (var stack in Materials.Parse(seed.RewardMaterials))
            Assert.Equal(stack.Count, bag.GetValueOrDefault(stack.Key));

        var state = await State(p);
        Assert.Equal("cleared", Floor(state, 1).GetProperty("state").GetString());
        Assert.Equal("open", Floor(state, 2).GetProperty("state").GetString());
        Assert.Equal(1, state.GetProperty("highestCleared").GetInt32());

        // A retry can be won again, but pays nothing more.
        var again = await WinFloor(p, 1);
        Assert.Equal(0, again.GetProperty("result").GetProperty("coins").GetInt32());
        Assert.Equal(coinsAfterFirst + LevelUpCoins(again), Coins(await p.GetOk("/api/v1/me")));
        var bagAfter = new Dictionary<string, int>();
        await api.Db(async db => bagAfter = await Materials.Bag(db, id));
        foreach (var stack in Materials.Parse(seed.RewardMaterials))
            Assert.Equal(stack.Count, bagAfter.GetValueOrDefault(stack.Key));
        Assert.Equal(2, Floor(await State(p), 1).GetProperty("wins").GetInt32());
        await api.Db(async db => Assert.Equal(1, await db.TowerDuels.CountAsync(x => x.PlayerId == id && x.FirstClear)));
    }

    [Fact]
    public async Task GemRewardsArePaidOnTheFirstClearOnly()
    {
        var p = await api.NewPlayer();
        var id = await p.Id();
        // Put the player just below the Hollow Crown, the floor that pays gems.
        var crown = Tower.Seed.Single(x => x.RewardGems > 0);
        await api.Db(async db =>
        {
            for (var n = 1; n < crown.Number; n++) db.TowerClears.Add(new TowerClear { PlayerId = id, Floor = n, Wins = 1 });
            await Task.CompletedTask;
        });
        var gemsBefore = (await p.GetOk("/api/v1/me")).GetProperty("gems").GetInt32();
        await WinFloor(p, crown.Number);
        Assert.Equal(gemsBefore + crown.RewardGems, (await p.GetOk("/api/v1/me")).GetProperty("gems").GetInt32());
        await WinFloor(p, crown.Number);
        Assert.Equal(gemsBefore + crown.RewardGems, (await p.GetOk("/api/v1/me")).GetProperty("gems").GetInt32());
    }

    [Fact]
    public async Task LosingChangesNothingAndTheFloorCanBeRetried()
    {
        var p = await api.NewPlayer();
        await LoseFloor(p, 1);
        var state = await State(p);
        Assert.Equal("open", Floor(state, 1).GetProperty("state").GetString());
        Assert.Equal(0, state.GetProperty("highestCleared").GetInt32());

        // Forfeiting is a loss too, and the floor is still there to try again.
        var matchId = await Start(p, 1);
        await p.PostOk($"/api/v1/combat/{matchId}/give-up");
        Assert.Equal("open", Floor(await State(p), 1).GetProperty("state").GetString());
        await WinFloor(p, 1);
        Assert.Equal("cleared", Floor(await State(p), 1).GetProperty("state").GetString());
    }

    [Fact]
    public async Task AClearedFloorStaysClearedAfterLosingARetry()
    {
        var p = await api.NewPlayer();
        await WinFloor(p, 1);
        await WinFloor(p, 2);
        await LoseFloor(p, 1);
        var state = await State(p);
        Assert.Equal("cleared", Floor(state, 1).GetProperty("state").GetString());
        Assert.Equal("cleared", Floor(state, 2).GetProperty("state").GetString());
        Assert.Equal(2, state.GetProperty("highestCleared").GetInt32());
        Assert.Equal("open", Floor(state, 3).GetProperty("state").GetString());
    }

    [Fact]
    public async Task TowerDuelsNeverChangeLeagueOrRating()
    {
        var p = await api.NewPlayer();
        var id = await p.Id();
        (int, int, int, int) Read(Player x) => (x.League, x.Points, x.SkillRating, x.SeasonMatches);
        (int, int, int, int) before = default, after = default;
        await api.Db(async db => before = Read(await db.Players.AsNoTracking().SingleAsync(x => x.Id == id)));
        var won = await WinFloor(p, 1);
        var lost = await LoseFloor(p, 2);
        await api.Db(async db => after = Read(await db.Players.AsNoTracking().SingleAsync(x => x.Id == id)));
        Assert.Equal(before, after);
        foreach (var table in new[] { won, lost })
        {
            Assert.Equal(0, table.GetProperty("result").GetProperty("pointsDelta").GetInt32());
            Assert.Equal(0, table.GetProperty("result").GetProperty("ratingDelta").GetInt32());
            Assert.Null(table.GetProperty("turnSecondsLeft").GetString());
        }
    }

    [Fact]
    public async Task GauntletProgressCarriesOverWithoutPayingAgain()
    {
        var p = await api.NewPlayer();
        var id = await p.Id();
        await api.Db(async db =>
        {
            db.GauntletRuns.Add(new GauntletRun { Id = Guid.NewGuid(), PlayerId = id, Status = GauntletStatus.Lost, Floor = 4, FloorsCleared = 3 });
            await Task.CompletedTask;
        });
        var coinsBefore = Coins(await p.GetOk("/api/v1/me"));
        var state = await State(p);
        Assert.Equal(3, state.GetProperty("highestCleared").GetInt32());
        Assert.Equal("open", Floor(state, 4).GetProperty("state").GetString());
        Assert.Equal(coinsBefore, Coins(await p.GetOk("/api/v1/me")));
        // Carried-over floors were paid in the Gauntlet, so clearing one in the Tower pays nothing.
        Assert.Equal(0, (await WinFloor(p, 2)).GetProperty("result").GetProperty("coins").GetInt32());
    }

    [Fact]
    public async Task TowerWinsCountForTheTowerQuests()
    {
        var p = await api.NewPlayer();
        await WinFloor(p, 1);
        await WinFloor(p, 1);
        var realm = await p.GetOk("/api/v1/realm");
        JsonElement Objective(string key) => realm.GetProperty("objectives").EnumerateArray().Single(x => x.GetProperty("key").GetString() == key);
        Assert.Equal(2, Objective("daily-gauntlet").GetProperty("progress").GetInt32());
        Assert.Equal("Into the Tower", Objective("daily-gauntlet").GetProperty("name").GetString());
        Assert.Equal(2, Objective("gauntlet-climber").GetProperty("progress").GetInt32());
        Assert.Equal(1, Objective("crown-breaker").GetProperty("progress").GetInt32());
        Assert.Equal(2, Objective("daily-shade").GetProperty("progress").GetInt32());
    }

    [Fact]
    public async Task AnAdminBuildsEditsAndTakesDownAFloor()
    {
        var admin = await Admin();
        var player = await api.NewPlayer();
        Assert.Equal(HttpStatusCode.Forbidden, (await player.Put($"/api/v1/admin/tower/floors/{BuilderFloor}", new { name = "Nope" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Put($"/api/v1/admin/tower/floors/{BuilderFloor}", new { difficulty = "easy" })).StatusCode);   // no name
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Put("/api/v1/admin/tower/floors/101", new { name = "Too high" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Put($"/api/v1/admin/tower/floors/{BuilderFloor}", new { name = "Bad", difficulty = "impossible" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Put($"/api/v1/admin/tower/floors/{BuilderFloor}", new { name = "Bad", rewardMaterials = "made-up:2" })).StatusCode);

        var built = await ApiFactory.Ok(await admin.Put($"/api/v1/admin/tower/floors/{BuilderFloor}", new
        {
            name = "The Glass Stair", difficulty = "master", modifier = "The Shade starts with a 5-point ward.",
            shadeShield = 5, shadeMana = 1, shadeGear = new[] { 2, 1, 0, 0, 0, 0, 0, 0, 0 }, playerHpPenalty = 4,
            rewardCoins = 400, rewardGems = 3, rewardMaterials = "moonstone:1, shade-silk:2"
        }));
        var row = built.GetProperty("floors").EnumerateArray().Single(x => x.GetProperty("number").GetInt32() == BuilderFloor);
        Assert.Equal("The Glass Stair", row.GetProperty("name").GetString());
        Assert.Equal("moonstone:1,shade-silk:2", row.GetProperty("rewardMaterials").GetString());
        Assert.Equal(2, row.GetProperty("shadeGear")[0].GetInt32());

        var seen = Floor(await State(player), BuilderFloor);
        Assert.Equal("locked", seen.GetProperty("state").GetString());
        Assert.Equal("The Glass Stair", seen.GetProperty("floor").GetProperty("name").GetString());
        Assert.Equal(Tower.StartHp(4), seen.GetProperty("floor").GetProperty("startHp").GetInt32());

        // An edit changes only what it names.
        var edited = await ApiFactory.Ok(await admin.Put($"/api/v1/admin/tower/floors/{BuilderFloor}", new { rewardCoins = 450 }));
        row = edited.GetProperty("floors").EnumerateArray().Single(x => x.GetProperty("number").GetInt32() == BuilderFloor);
        Assert.Equal(450, row.GetProperty("rewardCoins").GetInt32());
        Assert.Equal("master", row.GetProperty("difficulty").GetString());

        await ApiFactory.Ok(await admin.Delete($"/api/v1/admin/tower/floors/{BuilderFloor}"));
        Assert.Equal("soon", Floor(await State(player), BuilderFloor).GetProperty("state").GetString());
    }

    [Fact]
    public async Task AFloorSomeoneClearedCannotBeTakenDown()
    {
        var admin = await Admin();
        var p = await api.NewPlayer();
        await WinFloor(p, 1);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.Delete("/api/v1/admin/tower/floors/1")).StatusCode);
        var floors = (await admin.GetOk("/api/v1/admin/tower")).GetProperty("floors");
        Assert.True(floors[0].GetProperty("clearedBy").GetInt32() >= 1);
    }
}
