using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class GoogleLoginApiTests(ApiFactory api)
{
    private const string Google = "/api/v1/auth/google";
    private static string Sub() => "g" + Guid.NewGuid().ToString("N")[..16];

    [Fact]
    public async Task TheLoginScreenIsToldTheClientId()
    {
        var options = await ApiFactory.Ok(await api.Anonymous().GetAsync("/api/v1/auth/options"));
        Assert.Equal("test-client.apps.googleusercontent.com", options.GetProperty("googleClientId").GetString());
    }

    [Fact]
    public async Task ANewGooglePlayerPicksAUsernameThenSignsStraightInNextTime()
    {
        var anon = api.Anonymous();
        var sub = Sub();
        var email = $"{sub}@gmail.test";
        var credential = FakeGoogle.Credential(sub, email, name: "Ada Lovelace");

        var first = await ApiFactory.Ok(await anon.PostAsJsonAsync(Google, new { credential }));
        Assert.True(first.GetProperty("needsUsername").GetBoolean());
        Assert.StartsWith("Ada_Lovelace", first.GetProperty("suggestion").GetString());

        // Rude names are refused here too.
        Assert.Equal(HttpStatusCode.BadRequest, (await anon.PostAsJsonAsync(Google, new { credential, username = "sh1tlord" })).StatusCode);
        var name = "ada" + sub[..8];
        var made = await ApiFactory.Ok(await anon.PostAsJsonAsync(Google, new { credential, username = name }));
        Assert.True(made.GetProperty("needsClass").GetBoolean());

        var again = await ApiFactory.Ok(await anon.PostAsJsonAsync(Google, new { credential }));
        Assert.False(again.TryGetProperty("needsUsername", out _));
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me/profile");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", again.GetProperty("token").GetString());
        var profile = await ApiFactory.Ok(await anon.SendAsync(request));
        Assert.Equal(name, profile.GetProperty("username").GetString());
        Assert.False(profile.GetProperty("hasPassword").GetBoolean());
        Assert.True(profile.GetProperty("google").GetBoolean());

        // With no password, the password form cannot be used to sign in.
        var login = await anon.PostAsJsonAsync("/api/v1/auth/login", new { identifier = name, password = "" + "anything-at-all" });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task AVerifiedGoogleEmailJoinsTheExistingAccountAndSignsOutOtherSessions()
    {
        var p = await api.NewPlayer();
        var email = $"{p.Username}@test.local";
        var result = await ApiFactory.Ok(await api.Anonymous().PostAsJsonAsync(Google, new { credential = FakeGoogle.Credential(Sub(), email) }));
        Assert.False(result.TryGetProperty("needsUsername", out _));
        Assert.Equal(HttpStatusCode.Unauthorized, await p.Status("/api/v1/me"));
        // The password still works as well.
        await ApiFactory.Ok(await api.Anonymous().PostAsJsonAsync("/api/v1/auth/login", new { identifier = p.Username, password = TestPlayer.Password }));
    }

    [Fact]
    public async Task AnUnverifiedEmailNeverJoinsSomeoneElsesAccount()
    {
        var p = await api.NewPlayer();
        var response = await api.Anonymous().PostAsJsonAsync(Google, new { credential = FakeGoogle.Credential(Sub(), $"{p.Username}@test.local", verified: false) });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await p.Status("/api/v1/me"));
    }

    [Fact]
    public async Task ABadGoogleTokenIsRefused()
    {
        var response = await api.Anonymous().PostAsJsonAsync(Google, new { credential = "bad|x|true|y" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AGoogleAccountCanSetAPasswordAndDeleteItselfByTypingDelete()
    {
        var anon = api.Anonymous();
        var sub = Sub();
        var credential = FakeGoogle.Credential(sub, $"{sub}@gmail.test");
        var name = "g" + sub[1..9];
        var token = (await ApiFactory.Ok(await anon.PostAsJsonAsync(Google, new { credential, username = name }))).GetProperty("token").GetString();
        HttpRequestMessage Signed(HttpMethod method, string path, object body)
        {
            var r = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
            r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return r;
        }
        // The first password needs no current password.
        var set = await ApiFactory.Ok(await anon.SendAsync(Signed(HttpMethod.Post, "/api/v1/me/password", new { currentPassword = "", newPassword = "my-new-pass-1" })));
        token = set.GetProperty("token").GetString();
        await ApiFactory.Ok(await anon.PostAsJsonAsync("/api/v1/auth/login", new { identifier = name, password = "my-new-pass-1" }));

        // Once it has a password, deleting needs it.
        Assert.Equal(HttpStatusCode.BadRequest, (await anon.SendAsync(Signed(HttpMethod.Delete, "/api/v1/me", new { confirm = "DELETE" }))).StatusCode);
        await ApiFactory.Ok(await anon.SendAsync(Signed(HttpMethod.Delete, "/api/v1/me", new { password = "my-new-pass-1" })));
        // The Google account is free again: signing in starts a new account.
        var after = await ApiFactory.Ok(await anon.PostAsJsonAsync(Google, new { credential }));
        Assert.True(after.GetProperty("needsUsername").GetBoolean());
    }

    [Fact]
    public async Task AGoogleAccountWithNoPasswordDeletesByTypingDelete()
    {
        var anon = api.Anonymous();
        var sub = Sub();
        var token = (await ApiFactory.Ok(await anon.PostAsJsonAsync(Google, new { credential = FakeGoogle.Credential(sub, $"{sub}@gmail.test"), username = "d" + sub[1..9] }))).GetProperty("token").GetString();
        HttpRequestMessage Delete(object body)
        {
            var r = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/me") { Content = JsonContent.Create(body) };
            r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return r;
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await anon.SendAsync(Delete(new { confirm = "nope" }))).StatusCode);
        await ApiFactory.Ok(await anon.SendAsync(Delete(new { confirm = "DELETE" })));
        await api.Db(async db => Assert.False(await db.Players.AnyAsync(x => x.GoogleSub == sub)));
    }
}
