using System.Collections.Concurrent;
using System.Text.Json;
using RuneReign.Api;
using Xunit;

namespace RuneReign.Tests.Api;

// Stands in for the real Web Push sender: keeps every message by device address, and can pretend a device has expired.
public sealed class FakePushSender : IPushSender
{
    public sealed record Sent(string Endpoint, string Kind, string Title, string Body);

    private readonly ConcurrentQueue<Sent> _sent = new();
    public ConcurrentDictionary<string, bool> Expired { get; } = new();

    public bool Configured => true;
    public string? PublicKey => "test-public-key";

    public Task<PushOutcome> Send(PushSubscriptionRow device, string payload, CancellationToken cancel)
    {
        if (Expired.ContainsKey(device.Endpoint)) return Task.FromResult(PushOutcome.Gone);
        var json = JsonDocument.Parse(payload).RootElement;
        _sent.Enqueue(new Sent(device.Endpoint, json.GetProperty("kind").GetString()!, json.GetProperty("title").GetString()!, json.GetProperty("body").GetString()!));
        return Task.FromResult(PushOutcome.Sent);
    }

    public List<Sent> To(string endpoint) => _sent.Where(x => x.Endpoint == endpoint).ToList();

    // Waits until every queued notification has been handled, so a test can also check that nothing was sent.
    public static async Task Flush()
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        while (Push.Pending > 0 && DateTime.UtcNow < until) await Task.Delay(20);
        Assert.Equal(0, Push.Pending);
    }
}
