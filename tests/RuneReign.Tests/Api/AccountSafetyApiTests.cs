using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace RuneReign.Tests.Api;

// Forgot password, deleting an account, the name filter and player reports.
[Collection(ApiCollection.Name)]
public sealed class AccountSafetyApiTests(ApiFactory api)
{
    private static string ResetToken(FakeMailer.Mail mail) => Regex.Match(mail.Text, @"reset=([0-9a-f]{64})").Groups[1].Value;

    [Fact]
    public async Task ForgotPasswordEmailsALinkThatWorksOnce()
    {
        var p = await api.NewPlayer();
        var email = $"{p.Username}@test.local";
        var anon = api.Anonymous();
        await ApiFactory.Ok(await anon.PostAsJsonAsync("/api/v1/auth/forgot", new { identifier = p.Username }));
        var mail = api.Mailer.LastTo(email);
        Assert.NotNull(mail);
        var token = ResetToken(mail!);
        Assert.Equal(64, token.Length);

        var reset = await ApiFactory.Ok(await anon.PostAsJsonAsync("/api/v1/auth/reset", new { token, password = "brand-new-pass" }));
        Assert.False(string.IsNullOrEmpty(reset.GetProperty("token").GetString()));
        // The old login is signed out, the new password works, and the link cannot be used again.
        Assert.Equal(HttpStatusCode.Unauthorized, await p.Status("/api/v1/me"));
        await ApiFactory.Ok(await anon.PostAsJsonAsync("/api/v1/auth/login", new { identifier = email, password = "brand-new-pass" }));
        var again = await anon.PostAsJsonAsync("/api/v1/auth/reset", new { token, password = "another-pass-1" });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task ForgotPasswordLooksTheSameForUnknownAccountsAndExpiredLinksFail()
    {
        var anon = api.Anonymous();
        var unknown = await ApiFactory.Ok(await anon.PostAsJsonAsync("/api/v1/auth/forgot", new { identifier = "nobody-here@test.local" }));
        Assert.True(unknown.GetProperty("sent").GetBoolean());

        var p = await api.NewPlayer();
        await ApiFactory.Ok(await anon.PostAsJsonAsync("/api/v1/auth/forgot", new { identifier = p.Username }));
        var token = ResetToken(api.Mailer.LastTo($"{p.Username}@test.local")!);
        await api.Db(async db => (await db.Players.SingleAsync(x => x.Username == p.Username)).ResetExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1));
        var expired = await anon.PostAsJsonAsync("/api/v1/auth/reset", new { token, password = "brand-new-pass" });
        Assert.Equal(HttpStatusCode.BadRequest, expired.StatusCode);
    }

    private static async Task<HttpResponseMessage> DeleteAccount(TestPlayer p, string password)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/me") { Content = JsonContent.Create(new { password }) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", p.Token);
        return await p.Client.SendAsync(request);
    }

    [Fact]
    public async Task DeletingAnAccountNeedsThePasswordAndRemovesPersonalDetails()
    {
        var p = await api.NewPlayer();
        Assert.Equal(HttpStatusCode.BadRequest, (await DeleteAccount(p, "wrong-password")).StatusCode);
        await ApiFactory.Ok(await p.Put("/api/v1/me/profile", new { motto = "Fear the frost" }));
        await ApiFactory.Ok(await DeleteAccount(p, TestPlayer.Password));

        Assert.Equal(HttpStatusCode.Unauthorized, await p.Status("/api/v1/me"));
        await api.Db(async db =>
        {
            Assert.False(await db.Players.AnyAsync(x => x.Username == p.Username || x.Email == $"{p.Username}@test.local"));
            var gone = await db.Players.SingleAsync(x => x.Email.EndsWith("@deleted.invalid") && x.Username.StartsWith("Gone_") && x.Motto == "" && x.DeletedAtUtc != null);
            Assert.True(gone.Banned);
        });
        // The name and email are free for someone new.
        var anon = api.Anonymous();
        await ApiFactory.Ok(await anon.PostAsJsonAsync("/api/v1/auth/register", new { username = p.Username, email = $"{p.Username}@test.local", password = "password123" }));
    }

    [Theory]
    [InlineData("FuckFace")]
    [InlineData("sh1tlord")]
    [InlineData("big_d1ck")]
    [InlineData("AdminBob")]
    [InlineData("Gone_abc")]
    public async Task RudeOrReservedNamesAreRefused(string name)
    {
        var response = await api.Anonymous().PostAsJsonAsync("/api/v1/auth/register", new { username = name, email = $"{Guid.NewGuid():N}@test.local", password = "password123" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("Classy")]
    [InlineData("Badminton")]
    [InlineData("Grapevine")]
    [InlineData("Assassin_7")]
    [InlineData("Therapist")]
    public async Task HarmlessNamesThatContainRudeLettersAreAllowed(string name)
    {
        var unique = name + Random.Shared.Next(100, 999);
        await ApiFactory.Ok(await api.Anonymous().PostAsJsonAsync("/api/v1/auth/register", new { username = unique, email = $"{Guid.NewGuid():N}@test.local", password = "password123" }));
    }

    [Fact]
    public async Task RudeMottosAreRefused()
    {
        var p = await api.NewPlayer();
        Assert.Equal(HttpStatusCode.BadRequest, (await p.Put("/api/v1/me/profile", new { motto = "you are all b1tches" })).StatusCode);
        await ApiFactory.Ok(await p.Put("/api/v1/me/profile", new { motto = "Class is in session" }));
    }

    [Fact]
    public async Task ReportsReachTheAdminsAndCanBeClosed()
    {
        var reporter = await api.NewPlayer();
        var rude = await api.NewPlayer();
        Assert.Equal(HttpStatusCode.BadRequest, (await reporter.Post($"/api/v1/players/{reporter.Username}/report", new { reason = "name" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await reporter.Post($"/api/v1/players/{rude.Username}/report", new { reason = "nonsense" })).StatusCode);
        await reporter.PostOk($"/api/v1/players/{rude.Username}/report", new { reason = "abuse", note = "Insulted me after the duel" });
        // Reporting the same player again updates the open report instead of adding another.
        await reporter.PostOk($"/api/v1/players/{rude.Username}/report", new { reason = "name" });

        var admin = await api.NewPlayer();
        await api.Db(async db => (await db.Players.SingleAsync(x => x.Username == admin.Username)).IsAdmin = true);
        var open = await admin.GetOk("/api/v1/admin/reports");
        var mine = open.EnumerateArray().Where(x => x.GetProperty("reported").GetString() == rude.Username).ToList();
        Assert.Single(mine);
        Assert.Equal("name", mine[0].GetProperty("reason").GetString());
        Assert.Equal("Insulted me after the duel", mine[0].GetProperty("note").GetString());

        await admin.PostOk($"/api/v1/admin/reports/{mine[0].GetProperty("id").GetString()}/resolve");
        var after = await admin.GetOk("/api/v1/admin/reports");
        Assert.DoesNotContain(after.EnumerateArray(), x => x.GetProperty("reported").GetString() == rude.Username);
        // Players cannot see the reports.
        Assert.Equal(HttpStatusCode.Forbidden, await reporter.Status("/api/v1/admin/reports"));
    }
}
