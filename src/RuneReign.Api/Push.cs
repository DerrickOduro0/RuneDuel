using System.Collections.Concurrent;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Channels;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.EntityFrameworkCore;

namespace RuneReign.Api;

// One browser or installed app that agreed to receive notifications for a player.
// The endpoint is the push service address the browser gave us; P256dh and Auth are its keys for encrypting messages.
public sealed class PushSubscriptionRow
{
    public Guid Id { get; set; }
    public Guid PlayerId { get; set; }
    public required string Endpoint { get; set; }
    public required string P256dh { get; set; }
    public required string Auth { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

// The kinds of notification, each with its own switch in the player's settings.
public static class PushKind
{
    public const string Turn = "turn";
    public const string MatchFound = "match";
    public const string Challenge = "challenge";
    public const string Timer = "timer";
}

// A notification waiting to be sent. Tag lets a newer notification replace an older one on the device.
public sealed record PushNote(Guid PlayerId, string Kind, string Title, string Body, string Tag, string Url = "/");

public enum PushOutcome { Sent, Gone, Failed }

// Delivers one encrypted message to one device. The API tests swap in a fake that records what would be sent.
public interface IPushSender
{
    bool Configured { get; }
    string? PublicKey { get; }
    Task<PushOutcome> Send(PushSubscriptionRow device, string payload, CancellationToken cancel);
}

// The real sender, using the Web Push protocol with VAPID keys from WebPush:PublicKey, WebPush:PrivateKey and WebPush:Subject.
// Without keys it stays switched off, so a local copy of the game runs without them.
public sealed class WebPushSender : IPushSender
{
    private readonly PushServiceClient? _client;
    private readonly ILogger<WebPushSender> _log;

    public WebPushSender(IConfiguration config, ILogger<WebPushSender> log)
    {
        _log = log;
        var publicKey = config["WebPush:PublicKey"];
        var privateKey = config["WebPush:PrivateKey"];
        var subject = config["WebPush:Subject"];
        if (string.IsNullOrWhiteSpace(publicKey) || string.IsNullOrWhiteSpace(privateKey) || string.IsNullOrWhiteSpace(subject)) return;
        PublicKey = publicKey.Trim();
        _client = new PushServiceClient(new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
        {
            DefaultAuthentication = new VapidAuthentication(PublicKey, privateKey.Trim()) { Subject = subject.Trim() },
            // A turn notification is useless a few minutes later, so push services may drop it after that.
            DefaultTimeToLive = 300
        };
    }

    public bool Configured => _client is not null;
    public string? PublicKey { get; }

    public async Task<PushOutcome> Send(PushSubscriptionRow device, string payload, CancellationToken cancel)
    {
        if (_client is null) return PushOutcome.Failed;
        var subscription = new PushSubscription { Endpoint = device.Endpoint };
        subscription.SetKey(PushEncryptionKeyName.P256DH, device.P256dh);
        subscription.SetKey(PushEncryptionKeyName.Auth, device.Auth);
        try
        {
            await _client.RequestPushMessageDeliveryAsync(subscription, new PushMessage(payload) { Urgency = PushMessageUrgency.High }, cancel);
            return PushOutcome.Sent;
        }
        catch (PushServiceClientException error) when (error.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            // The player turned notifications off in the browser or the subscription expired: it will never work again.
            return PushOutcome.Gone;
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            _log.LogWarning("Push to {Host} failed: {Message}", SafeHost(device.Endpoint), error.Message);
            return PushOutcome.Failed;
        }
    }

    private static string SafeHost(string endpoint) => Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) ? uri.Host : "?";
}

// Notifications are queued here and sent by PushWorker, so no request ever waits on a push service.
// Also decides who is "away": the game should only buzz a player who is not already looking.
public static class Push
{
    // A player counts as looking if a visible game tab spoke to the server this recently, or for a duel, looked at the duel.
    public static readonly TimeSpan AwayAfter = TimeSpan.FromSeconds(20);
    // The turn-timer warning goes out when this many seconds are left on a turn that would forfeit the player.
    public const int TimerWarnSeconds = 15;

    private static readonly Channel<PushNote> Queue = Channel.CreateBounded<PushNote>(
        new BoundedChannelOptions(2000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
    private static int _pending;
    // When each player last had a visible game tab (see TrackVisibility). In memory: the API runs as one instance.
    private static readonly ConcurrentDictionary<Guid, DateTime> VisibleAt = new();

    public static ChannelReader<PushNote> Reader => Queue.Reader;
    // Notes queued but not yet handled. The tests wait for this to reach zero.
    public static int Pending => Volatile.Read(ref _pending);
    internal static void Done() => Interlocked.Decrement(ref _pending);

    public static void Enqueue(PushNote note)
    {
        if (note.PlayerId == ShadeOpponent.Id) return;
        Interlocked.Increment(ref _pending);
        if (!Queue.Writer.TryWrite(note)) Interlocked.Decrement(ref _pending);
    }

    // The game sends X-App-Visible: 1 while its tab is on screen. Hidden tabs keep polling, so polling alone does not mean looking.
    public static async Task TrackVisibility(HttpContext context, Func<Task> next)
    {
        if (context.Request.Headers["X-App-Visible"] == "1"
            && Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            VisibleAt[id] = DateTime.UtcNow;
        await next();
    }

    public static bool AppVisible(Guid playerId) => VisibleAt.TryGetValue(playerId, out var at) && DateTime.UtcNow - at < AwayAfter;

    // Looking at a duel means a visible tab and a recent read of that duel (LastSeenA/B, set by MarkSeen).
    public static bool AwayFromDuel(CombatMatch match, Guid playerId)
    {
        var seen = match.PlayerAId == playerId ? match.LastSeenA : match.LastSeenB;
        return !AppVisible(playerId) || seen is null || DateTime.UtcNow - seen.Value >= AwayAfter;
    }

    /* ---------- the triggers, each called with one line from where the event happens ---------- */

    // After a declaration: if the other player still has to declare and is not watching, tell them it is their turn.
    public static void YourTurn(CombatMatch match, Guid declarerId, string declarerName)
    {
        if (match.ShadeDifficulty is not null || match.CompletedAtUtc is not null) return;
        var otherIsA = match.PlayerAId != declarerId;
        var otherId = otherIsA ? match.PlayerAId : match.PlayerBId;
        if ((otherIsA ? match.PendingA : match.PendingB) is not null || (otherIsA ? match.PendingB : match.PendingA) is null) return;
        if (!AwayFromDuel(match, otherId)) return;
        Enqueue(new PushNote(otherId, PushKind.Turn, "Your turn", $"{declarerName} has declared. Your move, mage.", $"turn-{match.Id}"));
    }

    // A queued player was paired. They have only the accept window to press Enter Match, so only away players are told.
    public static void MatchFound(CombatMatch match)
    {
        foreach (var id in new[] { match.PlayerAId, match.PlayerBId })
            if (!AppVisible(id))
                Enqueue(new PushNote(id, PushKind.MatchFound, "Match found", "An opponent is waiting. Enter the match before the countdown ends.", $"match-{match.Id}"));
    }

    public static void ChallengeInvite(Guid inviteeId, string hostName)
    {
        if (AppVisible(inviteeId)) return;
        Enqueue(new PushNote(inviteeId, PushKind.Challenge, "Duel invite", $"{hostName} challenges you to a friendly duel.", $"challenge-{hostName}"));
    }

    // Turns already warned about, so each player hears once per turn. Old entries are dropped as they pile up.
    private static readonly ConcurrentDictionary<(Guid Match, int Turn, Guid Player), DateTime> Warned = new();

    // Looks for PvP turns that are about to time out on a player whose next miss forfeits the duel, and warns them.
    // Run by PushWorker every few seconds; the timer itself is applied when either player next reads the duel.
    public static async Task WarnTimers(RuneDbContext db, ServerSettings server)
    {
        if (server.TurnSeconds <= 0) return;
        var now = DateTime.UtcNow;
        var startedBefore = now.AddSeconds(-(server.TurnSeconds - TimerWarnSeconds));
        var turns = await db.CombatMatches
            .Where(x => x.CompletedAtUtc == null && x.AcceptDeadlineUtc == null && x.ShadeDifficulty == null
                && x.TurnStartedUtc != null && x.TurnStartedUtc <= startedBefore && (x.PendingA == null || x.PendingB == null))
            .ToListAsync();
        if (Warned.Count > 5000) foreach (var old in Warned.Where(x => now - x.Value > TimeSpan.FromHours(1))) Warned.TryRemove(old.Key, out _);
        foreach (var match in turns)
        {
            // The same rule as ApplyTurnTimer: only one side forfeits; if both have gone quiet, neither does.
            var forfeitA = match.PendingA is null && match.MissedTurnsA + 1 >= Duels.Forfeits(server);
            var forfeitB = match.PendingB is null && match.MissedTurnsB + 1 >= Duels.Forfeits(server);
            if (forfeitA == forfeitB) continue;
            var left = Duels.TurnSecondsLeft(match, server) is int l ? l - server.AcceptGraceSeconds : 0;
            if (left <= 0) continue;
            var id = forfeitA ? match.PlayerAId : match.PlayerBId;
            if (!AwayFromDuel(match, id) || !Warned.TryAdd((match.Id, match.Turn, id), now)) continue;
            Enqueue(new PushNote(id, PushKind.Timer, "Declare now or forfeit",
                $"Your turn timer runs out in {left} seconds. Missing it forfeits the duel.", $"turn-{match.Id}"));
        }
    }
}

// Sends queued notifications one by one: checks the player's switches and rate limit, encrypts and posts to every device,
// and forgets devices the push service says are gone. Also runs the turn-timer check every few seconds.
public sealed class PushWorker(IServiceScopeFactory scopes, IPushSender sender, ILogger<PushWorker> log) : BackgroundService
{
    // At most one notification of a kind per player in this window, and a cap per hour, so a busy duel cannot flood a phone.
    private static readonly TimeSpan KindGap = TimeSpan.FromSeconds(10);
    private const int PerHour = 30;
    private readonly ConcurrentDictionary<(Guid, string), DateTime> _lastKind = new();
    private readonly ConcurrentDictionary<Guid, Queue<DateTime>> _hour = new();

    protected override Task ExecuteAsync(CancellationToken stop) => Task.WhenAll(SendLoop(stop), TimerLoop(stop));

    private async Task SendLoop(CancellationToken stop)
    {
        await foreach (var note in Push.Reader.ReadAllAsync(stop))
        {
            try { await Deliver(note, stop); }
            catch (Exception error) when (error is not OperationCanceledException) { log.LogError(error, "Sending a notification failed."); }
            finally { Push.Done(); }
        }
    }

    private async Task TimerLoop(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await Push.WarnTimers(scope.ServiceProvider.GetRequiredService<RuneDbContext>(), LiveConfig.Server);
            }
            catch (Exception error) when (error is not OperationCanceledException) { log.LogWarning(error, "Turn timer check failed."); }
            await Task.Delay(TimeSpan.FromSeconds(4), stop);
        }
    }

    private async Task Deliver(PushNote note, CancellationToken stop)
    {
        if (!sender.Configured) return;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RuneDbContext>();
        var devices = await db.PushSubscriptions.Where(x => x.PlayerId == note.PlayerId).ToListAsync(stop);
        if (devices.Count == 0) return;
        if (!PushSettings.Allows(await db.PlayerSettings.FindAsync([note.PlayerId], stop), note.Kind)) return;
        if (!TakeAllowance(note)) return;
        var payload = JsonSerializer.Serialize(new { title = note.Title, body = note.Body, tag = note.Tag, kind = note.Kind, url = note.Url });
        foreach (var device in devices)
            if (await sender.Send(device, payload, stop) == PushOutcome.Gone) db.PushSubscriptions.Remove(device);
        await db.SaveChangesAsync(stop);
    }

    private bool TakeAllowance(PushNote note)
    {
        var now = DateTime.UtcNow;
        if (_lastKind.TryGetValue((note.PlayerId, note.Kind), out var last) && now - last < KindGap) return false;
        var hour = _hour.GetOrAdd(note.PlayerId, _ => new Queue<DateTime>());
        while (hour.Count > 0 && now - hour.Peek() > TimeSpan.FromHours(1)) hour.Dequeue();
        if (hour.Count >= PerHour) return false;
        hour.Enqueue(now);
        _lastKind[(note.PlayerId, note.Kind)] = now;
        return true;
    }
}

// The notification switches live in PlayerSettings. They are stored as opt-outs (No...Push), so players with no
// settings row, and rows saved before these switches existed, get every notification without any database default.
public static class PushSettings
{
    public static bool Allows(PlayerSettings? row, string kind) => row is null || kind switch
    {
        PushKind.Turn => !row.NoTurnPush,
        PushKind.MatchFound => !row.NoMatchPush,
        PushKind.Challenge => !row.NoChallengePush,
        PushKind.Timer => !row.NoTimerPush,
        _ => true
    };
}
