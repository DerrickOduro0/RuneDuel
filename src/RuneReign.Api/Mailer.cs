using System.Net.Http.Json;

namespace RuneReign.Api;

// Sends the game's emails (only password resets for now).
// Uses Brevo's web API rather than SMTP, because free hosts such as Render block outgoing SMTP ports.
// Set Email:BrevoApiKey and Email:From (a sender address verified in Brevo). Without them no email is sent:
// in Development the message is written to the log instead, so the reset link can be copied from there.
public interface IMailer
{
    bool Enabled { get; }
    Task<bool> Send(string to, string subject, string text, string html, CancellationToken cancel = default);
}

public sealed class BrevoMailer(HttpClient http, IConfiguration config, IWebHostEnvironment env, ILogger<BrevoMailer> log) : IMailer
{
    private readonly string? _key = config["Email:BrevoApiKey"];
    private readonly string? _from = config["Email:From"];
    private readonly string _fromName = config["Email:FromName"] ?? "Rune Duel";

    public bool Enabled => !string.IsNullOrWhiteSpace(_key) && !string.IsNullOrWhiteSpace(_from);

    public async Task<bool> Send(string to, string subject, string text, string html, CancellationToken cancel = default)
    {
        if (!Enabled)
        {
            if (env.IsDevelopment()) log.LogInformation("Email not set up. Would send to {To}: {Subject}\n{Text}", to, subject, text);
            else log.LogWarning("Email is not set up (Email:BrevoApiKey, Email:From), so an email to a player was not sent.");
            return false;
        }
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email")
        {
            Content = JsonContent.Create(new
            {
                sender = new { email = _from, name = _fromName },
                to = new[] { new { email = to } },
                subject,
                textContent = text,
                htmlContent = html
            })
        };
        request.Headers.Add("api-key", _key);
        try
        {
            using var response = await http.SendAsync(request, cancel);
            if (response.IsSuccessStatusCode) return true;
            log.LogWarning("Brevo refused an email: {Status} {Body}", (int)response.StatusCode, await response.Content.ReadAsStringAsync(cancel));
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            log.LogWarning(error, "Could not reach Brevo to send an email.");
        }
        return false;
    }
}
