using System.Security.Cryptography;
using System.Text;

namespace RuneReign.Api;

// Works out which address a request really came from, for the login and sign-up rate limits.
//
// The game's pages (Vercel) forward /api calls to this server (Render, which sits behind Cloudflare).
// - Vercel replaces any X-Forwarded-For a browser sends with the real address, so on a call that came through Vercel
//   the first entry can be trusted.
// - Anyone can also call this server directly, and Render keeps whatever X-Forwarded-For they send. On those calls the
//   header is worthless; Cloudflare's CF-Connecting-IP (or True-Client-IP), which the caller cannot set, is used instead.
// A call proves it came through Vercel by carrying the shared secret (Network:ProxySecret here, PROXY_SECRET on Vercel)
// that frontend/proxy.js adds.
public sealed record ClientAddressOptions(string? ProxySecret, IReadOnlyList<string> ClientIpHeaders)
{
    public const string ProxyHeader = "X-Rune-Proxy";
    public static readonly string[] DefaultClientIpHeaders = ["CF-Connecting-IP", "True-Client-IP"];

    public static ClientAddressOptions From(IConfiguration config)
    {
        var secret = config["Network:ProxySecret"];
        var headers = (config["Network:ClientIpHeaders"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new(string.IsNullOrWhiteSpace(secret) ? null : secret.Trim(), headers.Length > 0 ? headers : DefaultClientIpHeaders);
    }
}

public static class ClientAddresses
{
    // Set once at start-up from configuration.
    public static ClientAddressOptions Options { get; set; } = new(null, ClientAddressOptions.DefaultClientIpHeaders);

    public static string Of(HttpContext http) => Of(http, Options);

    public static string Of(HttpContext http, ClientAddressOptions options)
    {
        var forwarded = FirstForwarded(http);
        // Until the secret is set on both sides, keep the old behaviour, so calls through Vercel are not all counted
        // as one address (Vercel's). Program.cs warns about this in Production.
        if (options.ProxySecret is null) return forwarded ?? Remote(http);
        if (CameThroughProxy(http, options.ProxySecret)) return forwarded ?? Remote(http);
        foreach (var header in options.ClientIpHeaders)
        {
            var value = http.Request.Headers[header].ToString().Split(',')[0].Trim();
            if (value.Length > 0) return value;
        }
        return Remote(http);
    }

    public static bool CameThroughProxy(HttpContext http, string? secret)
    {
        if (secret is null) return false;
        var sent = http.Request.Headers[ClientAddressOptions.ProxyHeader].ToString();
        // Compared in constant time, so the secret cannot be guessed one character at a time from response timings.
        return sent.Length > 0 && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(sent), Encoding.UTF8.GetBytes(secret));
    }

    private static string? FirstForwarded(HttpContext http)
    {
        var first = http.Request.Headers["X-Forwarded-For"].ToString().Split(',')[0].Trim();
        return first.Length > 0 ? first : null;
    }

    private static string Remote(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
