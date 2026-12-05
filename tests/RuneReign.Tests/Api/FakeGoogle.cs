using RuneReign.Api;

namespace RuneReign.Tests.Api;

// Stands in for Google: a "credential" is just "subject|email|verified|name", so tests can sign in as anyone.
public sealed class FakeGoogle : IGoogleTokenValidator
{
    public string? ClientId => "test-client.apps.googleusercontent.com";

    public Task<GoogleIdentity?> Validate(string credential)
    {
        var parts = credential.Split('|');
        return Task.FromResult(parts.Length == 4 && parts[0] != "bad" ? new GoogleIdentity(parts[0], parts[1], parts[2] == "true", parts[3]) : null);
    }

    public static string Credential(string subject, string email, bool verified = true, string name = "Test Mage") => $"{subject}|{email}|{verified.ToString().ToLowerInvariant()}|{name}";
}
