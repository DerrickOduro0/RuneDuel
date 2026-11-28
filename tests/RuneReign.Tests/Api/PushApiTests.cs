using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RuneReign.Api;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class PushApiTests(ApiFactory api) : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await api.Setting("TurnSeconds", "45");
        await api.Setting("MissedTurnsForfeit", "3");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private FakePushSender Sender => api.PushSender;

    // Turns notifications on for a made-up device and returns its address.
    private static async Task<string> Subscribe(TestPlayer p)
    {
        var endpoint = $"https://push.test/{Guid.NewGuid():N}";
        await p.PostOk("/api/v1/me/push", new { endpoint, keys = new { p256dh = "BOr-test-key", auth = "auth-test" } });
        return endpoint;
    }

    private async Task<(TestPlayer Host, TestPlayer Guest, Guid MatchId)> FriendDuel()
    {
        var host = await api.NewPlayer();
        var guest = await api.NewPlayer("Flamecaller");
        var code = (await host.PostOk("/api/v1/challenges")).GetProperty("code").GetString();
        var joined = await guest.PostOk("/api/v1/challenges/join", new { code });
        return (host, guest, joined.GetProperty("matchId").GetGuid());
    }

    private static Task<HttpResponseMessage> Declare(TestPlayer p, Guid matchId, string state = "Bind") =>
        p.Post($"/api/v1/combat/{matchId}/action", new { state });

    private Task<HttpResponseMessage> Delete(TestPlayer p, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/me/push") { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new("Bearer", p.Token);
        return p.Client.SendAsync(request);
    }

    private static List<string> Kinds(List<FakePushSender.Sent> sent) => sent.Select(x => x.Kind).ToList();

    [Fact]
    public async Task SubscribeAndUnsubscribeADevice()
    {
        var p = await api.NewPlayer();
        var info = await p.GetOk("/api/v1/me/push");
        Assert.True(info.GetProperty("configured").GetBoolean());
        Assert.Equal("test-public-key", info.GetProperty("publicKey").GetString());
        Assert.Equal(0, info.GetProperty("devices").GetInt32());

        var endpoint = await Subscribe(p);
        // Subscribing the same device again does not add a second row.
        await p.PostOk("/api/v1/me/push", new { endpoint, keys = new { p256dh = "BOr-new-key", auth = "auth-new" } });
        Assert.Equal(1, (await p.GetOk("/api/v1/me/push")).GetProperty("devices").GetInt32());

        var removed = await ApiFactory.Ok(await Delete(p, new { endpoint }));
        Assert.Equal(0, removed.GetProperty("devices").GetInt32());
    }

    [Fact]
    public async Task SubscriptionsMustBeHttpsWithKeys()
    {
        var p = await api.NewPlayer();
        Assert.Equal(HttpStatusCode.BadRequest, (await p.Post("/api/v1/me/push", new { endpoint = "http://push.test/x", keys = new { p256dh = "a", auth = "b" } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await p.Post("/api/v1/me/push", new { endpoint = "https://push.test/x", keys = new { p256dh = "", auth = "b" } })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Anonymous().PostAsJsonAsync("/api/v1/me/push", new { endpoint = "https://push.test/y" })).StatusCode);
    }

    [Theory]
    [InlineData("https://example.com/push/1")]
    [InlineData("https://localhost/push")]
    [InlineData("https://10.0.0.5/push")]
    [InlineData("https://fcm.googleapis.com.evil.example/push")]
    [InlineData("https://evilfcm.googleapis.com.example/push")]
    [InlineData("https://fcm.googleapis.com:8443/fcm/send/x")]
    public async Task OnlyRealPushServicesAreAccepted(string endpoint)
    {
        var p = await api.NewPlayer();
        var response = await p.Post("/api/v1/me/push", new { endpoint, keys = new { p256dh = "key", auth = "auth" } });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc")]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/abc")]
    [InlineData("https://wns2-db5p.notify.windows.com/w/?token=abc")]
    [InlineData("https://web.push.apple.com/abc")]
    public void BrowserPushServicesAreKnown(string endpoint) =>
        Assert.True(RuneReign.Api.PushEndpoints.IsKnownPushHost(new Uri(endpoint).Host, []));

    [Fact]
    public async Task ADeviceBelongsToWhoeverSubscribedItLast()
    {
        var first = await api.NewPlayer();
        var second = await api.NewPlayer();
        var endpoint = await Subscribe(first);
        await second.PostOk("/api/v1/me/push", new { endpoint, keys = new { p256dh = "BOr-test-key", auth = "auth-test" } });
        Assert.Equal(0, (await first.GetOk("/api/v1/me/push")).GetProperty("devices").GetInt32());
        Assert.Equal(1, (await second.GetOk("/api/v1/me/push")).GetProperty("devices").GetInt32());
    }

    [Fact]
    public async Task YourTurnGoesOnlyToTheAwayOpponent()
    {
        var (host, guest, matchId) = await FriendDuel();
        var hostDevice = await Subscribe(host);
        var guestDevice = await Subscribe(guest);

        await ApiFactory.Ok(await Declare(host, matchId));
        await FakePushSender.Flush();

        Assert.Equal([PushKind.Turn], Kinds(Sender.To(guestDevice)));
        Assert.Contains(host.Username, Sender.To(guestDevice)[0].Body);
        Assert.Empty(Sender.To(hostDevice));
    }

    [Fact]
    public async Task NoTurnNotificationWhileTheOpponentWatchesTheDuel()
    {
        var (host, guest, matchId) = await FriendDuel();
        var guestDevice = await Subscribe(guest);
        guest.Visible = true;
        await guest.GetOk($"/api/v1/combat/{matchId}");

        await ApiFactory.Ok(await Declare(host, matchId));
        await FakePushSender.Flush();

        Assert.Empty(Sender.To(guestDevice));
    }

    [Fact]
    public async Task TurnNotificationWhenInTheAppButNotLookingAtTheDuel()
    {
        var (host, guest, matchId) = await FriendDuel();
        var guestDevice = await Subscribe(guest);
        guest.Visible = true;
        await guest.GetOk("/api/v1/me/settings");
        await api.Db(async db => (await db.CombatMatches.SingleAsync(x => x.Id == matchId)).LastSeenB = DateTime.UtcNow.AddSeconds(-30));

        await ApiFactory.Ok(await Declare(host, matchId));
        await FakePushSender.Flush();

        Assert.Equal([PushKind.Turn], Kinds(Sender.To(guestDevice)));
    }

    [Fact]
    public async Task NoTurnNotificationWhenTheRoundResolves()
    {
        var (host, guest, matchId) = await FriendDuel();
        var hostDevice = await Subscribe(host);
        var guestDevice = await Subscribe(guest);
        host.Visible = true;
        await host.GetOk($"/api/v1/combat/{matchId}");
        guest.Visible = true;
        await ApiFactory.Ok(await Declare(guest, matchId));   // host is watching: no notification
        await ApiFactory.Ok(await Declare(host, matchId));    // round resolves: nobody is waiting on anyone
        await FakePushSender.Flush();

        Assert.Empty(Sender.To(hostDevice));
        Assert.Empty(Sender.To(guestDevice));
    }

    [Fact]
    public async Task MatchFoundGoesOnlyToTheAwayPlayer()
    {
        var away = await api.NewPlayer();
        var here = await api.NewPlayer("Fateweaver");
        var awayDevice = await Subscribe(away);
        var hereDevice = await Subscribe(here);
        here.Visible = true;

        await away.PostOk("/api/v1/matchmaking/queue", new { mode = "casual" });
        await here.PostOk("/api/v1/matchmaking/queue", new { mode = "casual" });
        await FakePushSender.Flush();

        Assert.Equal("found", (await away.GetOk("/api/v1/matchmaking/status")).GetProperty("status").GetString());
        Assert.Equal([PushKind.MatchFound], Kinds(Sender.To(awayDevice)));
        Assert.Empty(Sender.To(hereDevice));
    }

    private static async Task MakeFriends(TestPlayer a, TestPlayer b)
    {
        await a.PostOk("/api/v1/friends/requests", new { username = b.Username });
        await b.PostOk("/api/v1/friends/requests", new { username = a.Username });
    }

    [Fact]
    public async Task ChallengeInviteGoesToTheAwayFriend()
    {
        var host = await api.NewPlayer();
        var friend = await api.NewPlayer();
        await MakeFriends(host, friend);
        var hostDevice = await Subscribe(host);
        var friendDevice = await Subscribe(friend);

        await host.PostOk($"/api/v1/friends/{await friend.Id()}/challenge");
        await FakePushSender.Flush();

        Assert.Equal([PushKind.Challenge], Kinds(Sender.To(friendDevice)));
        Assert.Contains(host.Username, Sender.To(friendDevice)[0].Body);
        Assert.Empty(Sender.To(hostDevice));
    }

    [Fact]
    public async Task NoChallengeNotificationWhileTheFriendHasTheGameOpen()
    {
        var host = await api.NewPlayer();
        var friend = await api.NewPlayer();
        await MakeFriends(host, friend);
        var friendDevice = await Subscribe(friend);
        friend.Visible = true;
        await friend.GetOk("/api/v1/friends/summary");

        await host.PostOk($"/api/v1/friends/{await friend.Id()}/challenge");
        await FakePushSender.Flush();

        Assert.Empty(Sender.To(friendDevice));
    }

    private async Task WarnTimers()
    {
        using var scope = api.Services.CreateScope();
        await Push.WarnTimers(scope.ServiceProvider.GetRequiredService<RuneDbContext>(), LiveConfig.Server);
        await FakePushSender.Flush();
    }

    [Fact]
    public async Task TimerWarningGoesToThePlayerAboutToForfeit()
    {
        var (host, guest, matchId) = await FriendDuel();
        var hostDevice = await Subscribe(host);
        var guestDevice = await Subscribe(guest);
        await ApiFactory.Ok(await Declare(host, matchId));
        // The guest has already let the timer run out twice; ten seconds are left on the third.
        await api.Db(async db =>
        {
            var match = await db.CombatMatches.SingleAsync(x => x.Id == matchId);
            match.MissedTurnsB = 2;
            match.TurnStartedUtc = DateTime.UtcNow.AddSeconds(-35);
        });

        await WarnTimers();
        await WarnTimers();   // a second check in the same turn stays quiet

        Assert.Equal([PushKind.Turn, PushKind.Timer], Kinds(Sender.To(guestDevice)));
        Assert.Empty(Sender.To(hostDevice));
    }

    [Fact]
    public async Task NoTimerWarningWhenMissingTheTurnWouldNotForfeit()
    {
        var (host, guest, matchId) = await FriendDuel();
        var guestDevice = await Subscribe(guest);
        await ApiFactory.Ok(await Declare(host, matchId));
        await api.Db(async db => (await db.CombatMatches.SingleAsync(x => x.Id == matchId)).TurnStartedUtc = DateTime.UtcNow.AddSeconds(-35));

        await WarnTimers();

        Assert.Equal([PushKind.Turn], Kinds(Sender.To(guestDevice)));
    }

    [Fact]
    public async Task SettingsSwitchOffEachKind()
    {
        var p = await api.NewPlayer();
        var defaults = await p.GetOk("/api/v1/me/settings");
        foreach (var key in new[] { "pushTurn", "pushMatchFound", "pushChallenge", "pushTimer" })
            Assert.True(defaults.GetProperty(key).GetBoolean(), key);

        var saved = await ApiFactory.Ok(await p.Put("/api/v1/me/settings", new { pushTurn = false, pushTimer = false }));
        Assert.False(saved.GetProperty("pushTurn").GetBoolean());
        Assert.True(saved.GetProperty("pushMatchFound").GetBoolean());
        Assert.True(saved.GetProperty("pushChallenge").GetBoolean());
        Assert.False((await p.GetOk("/api/v1/me/settings")).GetProperty("pushTimer").GetBoolean());
    }

    [Fact]
    public async Task TurnSwitchedOffMeansNoTurnNotification()
    {
        var (host, guest, matchId) = await FriendDuel();
        var guestDevice = await Subscribe(guest);
        await ApiFactory.Ok(await guest.Put("/api/v1/me/settings", new { pushTurn = false }));

        await ApiFactory.Ok(await Declare(host, matchId));
        await FakePushSender.Flush();

        Assert.Empty(Sender.To(guestDevice));
    }

    [Fact]
    public async Task ChallengeSwitchedOffMeansNoInviteNotification()
    {
        var host = await api.NewPlayer();
        var friend = await api.NewPlayer();
        await MakeFriends(host, friend);
        var friendDevice = await Subscribe(friend);
        await ApiFactory.Ok(await friend.Put("/api/v1/me/settings", new { pushChallenge = false }));

        await host.PostOk($"/api/v1/friends/{await friend.Id()}/challenge");
        await FakePushSender.Flush();

        Assert.Empty(Sender.To(friendDevice));
    }

    [Fact]
    public async Task ExpiredDevicesAreForgotten()
    {
        var (host, guest, matchId) = await FriendDuel();
        var oldDevice = await Subscribe(guest);
        var newDevice = await Subscribe(guest);
        Sender.Expired[oldDevice] = true;

        await ApiFactory.Ok(await Declare(host, matchId));
        await FakePushSender.Flush();

        Assert.Single(Sender.To(newDevice));
        var left = new List<string>();
        await api.Db(async db => left = await db.PushSubscriptions.Where(x => x.Endpoint == oldDevice || x.Endpoint == newDevice).Select(x => x.Endpoint).ToListAsync());
        Assert.Equal([newDevice], left);
    }

    [Fact]
    public async Task NotificationsOfOneKindAreRateLimited()
    {
        var p = await api.NewPlayer();
        var device = await Subscribe(p);
        var id = await p.Id();
        for (var i = 0; i < 3; i++) Push.Enqueue(new PushNote(id, PushKind.Challenge, "Duel invite", $"invite {i}", "t"));
        Push.Enqueue(new PushNote(id, PushKind.Turn, "Your turn", "turn", "t"));
        await FakePushSender.Flush();

        Assert.Equal([PushKind.Challenge, PushKind.Turn], Kinds(Sender.To(device)));
    }
}
