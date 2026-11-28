using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RuneReign.Api;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class ReplayApiTests(ApiFactory api) : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await api.Setting("TurnSeconds", "45");
        await api.Setting("MissedTurnsForfeit", "3");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // Plays a friend duel to the end. The host always declares hostState; the guest cycles through all three.
    private async Task<(TestPlayer Host, TestPlayer Guest, Guid MatchId, List<string> GuestStates)> PlayedDuel(string hostState = "Break")
    {
        var host = await api.NewPlayer();
        var guest = await api.NewPlayer("Flamecaller");
        var code = (await host.PostOk("/api/v1/challenges")).GetProperty("code").GetString();
        var matchId = (await guest.PostOk("/api/v1/challenges/join", new { code })).GetProperty("matchId").GetGuid();
        string[] cycle = ["Flow", "Bind", "Break"];
        var guestStates = new List<string>();
        for (var turn = 0; turn < 80; turn++)
        {
            if ((await host.GetOk($"/api/v1/combat/{matchId}")).GetProperty("status").GetString() == "finished")
                return (host, guest, matchId, guestStates);
            await host.PostOk($"/api/v1/combat/{matchId}/action", new { state = hostState });
            await guest.PostOk($"/api/v1/combat/{matchId}/action", new { state = cycle[turn % 3] });
            guestStates.Add(cycle[turn % 3]);
        }
        throw new Exception("The duel did not finish in 80 turns.");
    }

    private static int Int(JsonElement e, string name) => e.GetProperty(name).GetInt32();

    [Fact]
    public async Task FinishedDuelReplaysStartToFinish()
    {
        var (host, guest, matchId, guestStates) = await PlayedDuel();
        var replay = await host.GetOk($"/api/v1/matches/{matchId}/replay");

        var rounds = replay.GetProperty("rounds").EnumerateArray().ToList();
        Assert.Equal(guestStates.Count, rounds.Count);
        Assert.Equal("knockout", replay.GetProperty("ending").GetString());
        Assert.Equal(host.Username, replay.GetProperty("me").GetProperty("name").GetString());
        Assert.Equal(guest.Username, replay.GetProperty("them").GetProperty("name").GetString());
        Assert.Equal("Flamecaller", replay.GetProperty("them").GetProperty("className").GetString());
        Assert.Equal(30, Int(replay.GetProperty("myStart"), "hp"));
        Assert.Equal(6, replay.GetProperty("them").GetProperty("runeFaces").GetArrayLength());
        Assert.Equal(8, replay.GetProperty("forms").GetArrayLength());

        for (var i = 0; i < rounds.Count; i++)
        {
            var r = rounds[i];
            Assert.Equal(i + 1, Int(r, "turn"));
            Assert.Equal("Break", r.GetProperty("me").GetProperty("state").GetString());
            Assert.Equal(guestStates[i], r.GetProperty("them").GetProperty("state").GetString());
            // Break beats Flow, loses to Bind.
            var expected = guestStates[i] switch { "Flow" => "won", "Bind" => "lost", _ => "even" };
            Assert.Equal(expected, r.GetProperty("clash").GetString());
            foreach (var side in new[] { "me", "them" })
            {
                var s = r.GetProperty(side);
                Assert.Equal(JsonValueKind.Number, s.GetProperty("shield").ValueKind);
                Assert.Equal(JsonValueKind.Number, s.GetProperty("mana").ValueKind);
                Assert.False(string.IsNullOrEmpty(s.GetProperty("symbol").GetString()));
            }
        }
        // The last round leaves the duel where the table left it.
        var table = await host.GetOk($"/api/v1/combat/{matchId}");
        Assert.Equal(Int(table, "myHp"), Int(rounds[^1].GetProperty("me"), "hp"));
        Assert.Equal(Int(table, "opponentHp"), Int(rounds[^1].GetProperty("them"), "hp"));
        Assert.True(Int(rounds[^1].GetProperty("me"), "hp") <= 0 || Int(rounds[^1].GetProperty("them"), "hp") <= 0);

        // The guest sees the same duel from the other side.
        var mirror = (await guest.GetOk($"/api/v1/matches/{matchId}/replay")).GetProperty("rounds").EnumerateArray().ToList();
        for (var i = 0; i < rounds.Count; i++)
        {
            Assert.Equal(Int(rounds[i].GetProperty("me"), "hp"), Int(mirror[i].GetProperty("them"), "hp"));
            Assert.Equal(Int(rounds[i].GetProperty("them"), "damageTaken"), Int(mirror[i].GetProperty("me"), "damageTaken"));
        }
    }

    [Fact]
    public async Task MatchStatsAddUpFromTheRounds()
    {
        var (host, guest, matchId, guestStates) = await PlayedDuel();
        var replay = await host.GetOk($"/api/v1/matches/{matchId}/replay");
        var rounds = replay.GetProperty("rounds").EnumerateArray().ToList();
        var stats = await host.GetOk($"/api/v1/matches/{matchId}/stats");
        Assert.Equal(replay.GetProperty("stats").GetRawText(), stats.GetRawText());

        var me = stats.GetProperty("me");
        var them = stats.GetProperty("them");
        Assert.Equal(rounds.Count, Int(stats, "rounds"));
        Assert.Equal(rounds.Count, Int(me.GetProperty("states"), "Break"));
        Assert.Equal(0, Int(me.GetProperty("states"), "Flow"));
        Assert.Equal(guestStates.Count(x => x == "Bind"), Int(them.GetProperty("states"), "Bind"));
        Assert.Equal(guestStates.Count(x => x == "Flow"), Int(me, "clashesWon"));
        Assert.Equal(guestStates.Count(x => x == "Bind"), Int(me, "clashesLost"));
        Assert.Equal(guestStates.Count(x => x == "Break"), Int(me, "clashesEven"));
        Assert.Equal(Int(me, "clashesWon"), Int(them, "clashesLost"));

        var dealt = rounds.Sum(r => Int(r.GetProperty("them"), "damageTaken"));
        var taken = rounds.Sum(r => Int(r.GetProperty("me"), "damageTaken"));
        Assert.Equal(dealt, Int(me, "damageDealt"));
        Assert.Equal(taken, Int(me, "damageTaken"));
        Assert.Equal(dealt, Int(them, "damageTaken"));
        Assert.Equal(rounds.Max(r => Int(r.GetProperty("them"), "damageTaken")), Int(me.GetProperty("biggestHit"), "damage"));

        // And the other player's numbers are the mirror image.
        var mirror = await guest.GetOk($"/api/v1/matches/{matchId}/stats");
        Assert.Equal(me.GetRawText(), mirror.GetProperty("them").GetRawText());
    }

    [Fact]
    public async Task PlayerStatsShowHabitsAndMatchups()
    {
        var (host, _, matchId, _) = await PlayedDuel("Bind");
        var replay = await host.GetOk($"/api/v1/matches/{matchId}/replay");
        var won = replay.GetProperty("match").GetProperty("result").GetString() == "win";

        var stats = await host.GetOk("/api/v1/me/duel-stats?last=10");

        Assert.Equal(1, Int(stats, "duels"));
        Assert.Equal(won ? 1 : 0, Int(stats, "wins"));
        Assert.Equal("Bind", stats.GetProperty("favoriteState").GetString());
        Assert.Equal(1.0, stats.GetProperty("favoriteShare").GetDouble());
        Assert.Equal(replay.GetProperty("rounds").GetArrayLength(), Int(stats.GetProperty("states").GetProperty("Bind"), "count"));
        var matchup = Assert.Single(stats.GetProperty("matchups").EnumerateArray());
        Assert.Equal("Frostwarden", matchup.GetProperty("myClass").GetString());
        Assert.Equal("Flamecaller", matchup.GetProperty("opponentClass").GetString());
        Assert.Equal(won ? 1.0 : 0.0, matchup.GetProperty("winRate").GetDouble());
    }

    [Fact]
    public async Task OtherPlayersCannotReadAPrivateReplay()
    {
        var (_, _, matchId, _) = await PlayedDuel();
        var stranger = await api.NewPlayer();
        Assert.Equal(HttpStatusCode.NotFound, await stranger.Status($"/api/v1/matches/{matchId}/replay"));
        Assert.Equal(HttpStatusCode.NotFound, await stranger.Status($"/api/v1/matches/{matchId}/stats"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.Client.GetAsync($"/api/v1/matches/{matchId}/replay")).StatusCode);
    }

    [Fact]
    public async Task UnfinishedDuelHasNoReplayYet()
    {
        var host = await api.NewPlayer();
        var guest = await api.NewPlayer();
        var code = (await host.PostOk("/api/v1/challenges")).GetProperty("code").GetString();
        var matchId = (await guest.PostOk("/api/v1/challenges/join", new { code })).GetProperty("matchId").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, await host.Status($"/api/v1/matches/{matchId}/replay"));
    }
}

// The player stats on hand-made duels, where every number is known in advance.
public sealed class PlayerStatsTests
{
    private static readonly Guid Me = Guid.NewGuid();
    private static readonly Guid Them = Guid.NewGuid();

    private static (CombatMatch, List<CombatRound>) Duel(bool meIsA, Guid? winner, string theirClass, params (string Mine, int MyHp, int TheirHp)[] rounds)
    {
        var m = new CombatMatch
        {
            Id = Guid.NewGuid(), PlayerAId = meIsA ? Me : Them, PlayerBId = meIsA ? Them : Me,
            ClassA = meIsA ? "Frostwarden" : theirClass, ClassB = meIsA ? theirClass : "Frostwarden",
            WinnerId = winner, IsDraw = winner is null, CompletedAtUtc = DateTime.UtcNow
        };
        var list = rounds.Select((r, i) => new CombatRound
        {
            MatchId = m.Id, Turn = i + 1,
            StateA = meIsA ? r.Mine : "Flow", StateB = meIsA ? "Flow" : r.Mine,
            HpA = meIsA ? r.MyHp : r.TheirHp, HpB = meIsA ? r.TheirHp : r.MyHp
        }).ToList();
        return (m, list);
    }

    [Fact]
    public void CountsStatesMatchupsAndComebacks()
    {
        var duels = new[]
        {
            // Struck first and won.
            Duel(true, Me, "Flamecaller", ("Break", 30, 25), ("Break", 20, 0)),
            // Fell behind, then came back to win (as player B).
            Duel(false, Me, "Flamecaller", ("Bind", 24, 30), ("Break", 24, 20), ("Break", 10, 0)),
            // Struck first but lost.
            Duel(true, Them, "Gravebound", ("Flow", 30, 28), ("Break", 0, 5)),
        };
        var stats = MatchReplayEndpoints.PlayerStats(Me, duels.Select(d => d.Item1).ToList(), duels.ToDictionary(d => d.Item1.Id, d => d.Item2), 20);

        Assert.Equal(3, stats.Duels);
        Assert.Equal(2, stats.Wins);
        Assert.Equal(1, stats.Losses);
        Assert.Equal(0.667, stats.WinRate);
        Assert.Equal(7, stats.Rounds);
        Assert.Equal(5, stats.States["Break"].Count);
        Assert.Equal(0.714, stats.States["Break"].Share);
        Assert.Equal("Break", stats.FavoriteState);
        Assert.Equal(new WinRecord(2, 1, 0.5), stats.StruckFirst);
        Assert.Equal(new WinRecord(2, 1, 0.5), stats.Trailed); // the comeback, and the loss
        var flame = stats.Matchups.Single(x => x.OpponentClass == "Flamecaller");
        Assert.Equal((2, 2, 1.0), (flame.Duels, flame.Wins, flame.WinRate));
        Assert.Equal(0.0, stats.Matchups.Single(x => x.OpponentClass == "Gravebound").WinRate);
    }

    [Fact]
    public void NoDuelsMeansNoRates()
    {
        var stats = MatchReplayEndpoints.PlayerStats(Me, [], [], 20);
        Assert.Equal(0, stats.Duels);
        Assert.Null(stats.WinRate);
        Assert.Null(stats.FavoriteState);
        Assert.Null(stats.StruckFirst.WinRate);
    }
}
