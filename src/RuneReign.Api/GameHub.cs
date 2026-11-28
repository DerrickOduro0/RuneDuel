using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace RuneReign.Api;

// The live connection at /hubs/game. Browsers keep it open so the server can say "something changed" the moment it
// does, instead of the game asking every second or two. It only ever carries a small hint; the game then reads the
// new state through the normal REST endpoints, which stay the source of truth (and all a client without this needs).
[Authorize]
public sealed class GameHub : Hub
{
    public const string Path = "/hubs/game";

    public static string PlayerGroup(Guid playerId) => $"player:{playerId}";

    // Every tab or device a player has open joins the player's group, so a push reaches all of them.
    // SignalR drops the connection from its groups by itself when it closes.
    public override async Task OnConnectedAsync()
    {
        if (Guid.TryParse(Context.UserIdentifier, out var playerId))
            await Groups.AddToGroupAsync(Context.ConnectionId, PlayerGroup(playerId));
        await base.OnConnectedAsync();
    }
}

// Sends the "changed" hints. Kinds: "combat" (a duel's table changed; matchId says which), "matchmaking" (a search
// found, accepted, started or lost its match) and "challenge" (someone took the player's friend code; matchId is the duel).
public sealed class GameEvents(IHubContext<GameHub> hub, ILogger<GameEvents> log)
{
    public const string Method = "changed";

    // Practice duels against the Shade have nobody else watching, so they push nothing.
    public Task Combat(CombatMatch match) =>
        match.ShadeDifficulty is not null ? Task.CompletedTask : Send("combat", match.Id, [match.PlayerAId, match.PlayerBId]);

    public Task Matchmaking(IEnumerable<Guid> players) => Send("matchmaking", null, players);

    public Task Challenge(Guid matchId, Guid hostId) => Send("challenge", matchId, [hostId]);

    // A push that fails must never fail the request that caused it: the players' slow polling still catches up.
    private async Task Send(string kind, Guid? matchId, IEnumerable<Guid> players)
    {
        var groups = players.Where(x => x != ShadeOpponent.Id).Distinct().Select(GameHub.PlayerGroup).ToList();
        if (groups.Count == 0) return;
        try
        {
            await hub.Clients.Groups(groups).SendAsync(Method, new { kind, matchId });
        }
        catch (Exception error)
        {
            log.LogWarning(error, "Could not push a {Kind} change.", kind);
        }
    }
}
