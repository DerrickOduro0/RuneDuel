using System.Collections.Concurrent;
using RuneReign.Api;

namespace RuneReign.Tests.Api;

// Keeps every email the game would send, so tests can read the reset link out of it.
public sealed class FakeMailer : IMailer
{
    public sealed record Mail(string To, string Subject, string Text);
    public ConcurrentQueue<Mail> Sent { get; } = new();
    public bool Enabled => true;

    public Task<bool> Send(string to, string subject, string text, string html, CancellationToken cancel = default)
    {
        Sent.Enqueue(new Mail(to, subject, text));
        return Task.FromResult(true);
    }

    public Mail? LastTo(string email) => Sent.LastOrDefault(x => x.To == email);
}
