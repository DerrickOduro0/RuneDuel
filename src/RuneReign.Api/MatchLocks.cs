namespace RuneReign.Api;

// One request at a time may change a combat match. Without this, both players locking in at the same moment
// each read the match before the other saved, so neither saw both states and the round never resolved.
// The lock lives in this server process, which is enough while the game runs as a single instance.
public static class MatchLocks
{
    private sealed class Entry
    {
        public readonly SemaphoreSlim Gate = new(1, 1);
        public int Users;
    }

    private static readonly Dictionary<Guid, Entry> Entries = new();

    public static async Task<IDisposable> Acquire(Guid matchId, CancellationToken cancel = default)
    {
        Entry entry;
        lock (Entries)
        {
            if (!Entries.TryGetValue(matchId, out entry!)) Entries[matchId] = entry = new Entry();
            entry.Users++;
        }
        try
        {
            await entry.Gate.WaitAsync(cancel);
        }
        catch
        {
            Leave(matchId, entry);
            throw;
        }
        return new Releaser(matchId, entry);
    }

    // Endpoint filter: holds the match's lock for the whole request, keyed by the {matchId} route value.
    public static async ValueTask<object?> Filter(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (!http.Request.RouteValues.TryGetValue("matchId", out var raw) || !Guid.TryParse(raw?.ToString(), out var matchId))
            return await next(context);
        using var _ = await Acquire(matchId, http.RequestAborted);
        return await next(context);
    }

    private static void Leave(Guid matchId, Entry entry)
    {
        lock (Entries)
        {
            if (--entry.Users == 0) Entries.Remove(matchId);
        }
    }

    private sealed class Releaser(Guid matchId, Entry entry) : IDisposable
    {
        private int _done;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _done, 1) == 1) return;
            entry.Gate.Release();
            Leave(matchId, entry);
        }
    }
}
