using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace RuneReign.Tests.Api;

// The live hub at /hubs/game: who may connect, and that changes reach both players without anyone polling.
[Collection(ApiCollection.Name)]
public sealed class LiveApiTests(ApiFactory api) : IAsyncLifetime
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private readonly List<HubConnection> _connections = [];

    public async Task InitializeAsync()
    {
        await api.Setting("TurnSeconds", "45");
        await api.Setting("MissedTurnsForfeit", "3");
        await api.Setting("TurnSweepSeconds", "0");
    }

    public async Task DisposeAsync()
    {
        foreach (var connection in _connections) await connection.DisposeAsync();
        await api.Setting("TurnSweepSeconds", "0");
    }

    private record Change(string Kind, Guid? MatchId);

    // Connects a player and collects every "changed" hint they receive.
    private async Task<Inbox> Connect(TestPlayer player)
    {
        var connection = api.Live(player.Token);
        _connections.Add(connection);
        var inbox = new Inbox();
        connection.On<Change>("changed", inbox.Add);
        await connection.StartAsync();
        return inbox;
    }

    private sealed class Inbox
    {
        private readonly List<Change> _seen = [];
        private readonly SemaphoreSlim _arrived = new(0);

        public void Add(Change change)
        {
            lock (_seen) _seen.Add(change);
            _arrived.Release();
        }

        public async Task<Change> Next(Func<Change, bool> match)
        {
            var until = DateTime.UtcNow + Wait;
            while (true)
            {
                lock (_seen)
                {
                    var hit = _seen.FirstOrDefault(match);
                    if (hit is not null) return hit;
                }
                var left = until - DateTime.UtcNow;
                if (left <= TimeSpan.Zero || !await _arrived.WaitAsync(left))
                    throw new TimeoutException("No matching push arrived.");
            }
        }
    }

    private async Task<(TestPlayer Host, TestPlayer Guest, Guid MatchId)> FriendDuel()
    {
        var host = await api.NewPlayer();
        var guest = await api.NewPlayer("Flamecaller");
        var code = (await host.PostOk("/api/v1/challenges")).GetProperty("code").GetString();
        var joined = await guest.PostOk("/api/v1/challenges/join", new { code });
        return (host, guest, joined.GetProperty("matchId").GetGuid());
    }

    // Asks the negotiate step with a ?access_token= login, as the browser does before opening the WebSocket.
    private async Task<HttpStatusCode> Negotiate(string token)
    {
        var client = api.Anonymous();
        var response = await client.PostAsync($"/hubs/game/negotiate?negotiateVersion=1&access_token={Uri.EscapeDataString(token)}", null);
        return response.StatusCode;
    }

    [Fact]
    public async Task DeclaringPushesToBothPlayers()
    {
        var (host, guest, matchId) = await FriendDuel();
        var hostInbox = await Connect(host);
        var guestInbox = await Connect(guest);

        await ApiFactory.Ok(await host.Post($"/api/v1/combat/{matchId}/action", new { state = "Bind" }));

        await guestInbox.Next(x => x.Kind == "combat" && x.MatchId == matchId);
        await hostInbox.Next(x => x.Kind == "combat" && x.MatchId == matchId);
    }

    [Fact]
    public async Task JoiningAFriendCodeTellsTheHost()
    {
        var host = await api.NewPlayer();
        var guest = await api.NewPlayer("Flamecaller");
        var hostInbox = await Connect(host);
        var code = (await host.PostOk("/api/v1/challenges")).GetProperty("code").GetString();

        var joined = await guest.PostOk("/api/v1/challenges/join", new { code });

        await hostInbox.Next(x => x.Kind == "challenge" && x.MatchId == joined.GetProperty("matchId").GetGuid());
    }

    [Fact]
    public async Task BadOrEndedLoginsCannotConnect()
    {
        var player = await api.NewPlayer();
        Assert.Equal(HttpStatusCode.OK, await Negotiate(player.Token));

        Assert.Equal(HttpStatusCode.Unauthorized, await Negotiate("not-a-token"));
        // A token signed with someone else's key.
        var forged = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            claims: [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes("some-other-key-that-is-long-enough-32")), SecurityAlgorithms.HmacSha256)));
        Assert.Equal(HttpStatusCode.Unauthorized, await Negotiate(forged));

        // Ending the player's sessions (new password, ban, sign out everywhere) refuses the old token here too.
        await api.Db(async db => (await db.Players.SingleAsync(x => x.Username == player.Username)).SessionVersion++);
        Assert.Equal(HttpStatusCode.Unauthorized, await Negotiate(player.Token));
        await Assert.ThrowsAnyAsync<Exception>(() => api.Live(player.Token).StartAsync());
    }

    [Fact]
    public async Task TheQueryTokenOnlyCountsForTheHub()
    {
        var player = await api.NewPlayer();
        var response = await api.Anonymous().GetAsync($"/api/v1/me?access_token={Uri.EscapeDataString(player.Token)}");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task TheSweepPlaysAnExpiredTurnWithoutAnyPoll()
    {
        var (host, guest, matchId) = await FriendDuel();
        await ApiFactory.Ok(await host.Post($"/api/v1/combat/{matchId}/action", new { state = "Bind" }));
        var hostInbox = await Connect(host);
        var guestInbox = await Connect(guest);
        await api.Db(async db => (await db.CombatMatches.SingleAsync(x => x.Id == matchId)).TurnStartedUtc = DateTime.UtcNow.AddHours(-1));

        await api.Setting("TurnSweepSeconds", "1");

        // Nobody asks for the table: the push itself says the turn was played.
        await guestInbox.Next(x => x.Kind == "combat" && x.MatchId == matchId);
        await hostInbox.Next(x => x.Kind == "combat" && x.MatchId == matchId);
        await api.Db(async db =>
        {
            var match = await db.CombatMatches.AsNoTracking().SingleAsync(x => x.Id == matchId);
            Assert.Equal(2, match.Turn);
            Assert.Equal("Bind", match.StatesA);
            Assert.Equal(0, match.MissedTurnsA);
            Assert.Equal(1, match.MissedTurnsB);
        });
    }
}
