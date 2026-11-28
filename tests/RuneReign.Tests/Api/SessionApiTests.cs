using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class SessionApiTests(ApiFactory api)
{
    private const string Me = "/api/v1/me";

    // Signs a token the way the development server does, so old and expired tokens can be made on demand.
    private static string Sign(IEnumerable<Claim> claims, DateTime expires) => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        claims: claims, expires: expires,
        signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes("development-only-change-this-jwt-key-32-chars")), SecurityAlgorithms.HmacSha256)));

    private static JwtSecurityToken Read(string token) => new JwtSecurityTokenHandler().ReadJwtToken(token);

    [Fact]
    public async Task LoginLastsThirtyDaysAndCarriesItsVersion()
    {
        var p = await api.NewPlayer();
        var token = Read(p.Token);
        Assert.InRange((token.ValidTo - DateTime.UtcNow).TotalDays, 29.9, 30.01);
        Assert.Equal("0", token.Claims.Single(x => x.Type == "sv").Value);
        Assert.Equal(HttpStatusCode.OK, await p.Status(Me));
    }

    [Fact]
    public async Task TokensFromBeforeVersionsStillWork()
    {
        var p = await api.NewPlayer();
        var legacy = Sign(Read(p.Token).Claims.Where(x => x.Type is not ("sv" or "exp")), DateTime.UtcNow.AddHours(1));
        Assert.Equal(HttpStatusCode.OK, await p.Status(Me, legacy));
    }

    [Fact]
    public async Task ExpiredTokenIsRefused()
    {
        var p = await api.NewPlayer();
        var expired = Sign(Read(p.Token).Claims.Where(x => x.Type != "exp"), DateTime.UtcNow.AddHours(-1));
        Assert.Equal(HttpStatusCode.Unauthorized, await p.Status(Me, expired));
    }

    [Fact]
    public async Task RefreshGivesAWorkingToken()
    {
        var p = await api.NewPlayer();
        var fresh = (await p.PostOk("/api/v1/auth/refresh")).GetProperty("token").GetString()!;
        Assert.Equal(HttpStatusCode.OK, await p.Status(Me, fresh));
        Assert.True(Read(fresh).ValidTo >= Read(p.Token).ValidTo);
    }

    [Fact]
    public async Task SignOutOtherDevicesEndsEveryOtherToken()
    {
        var p = await api.NewPlayer();
        var login = await api.Anonymous().PostAsJsonAsync("/api/v1/auth/login", new { identifier = p.Username, password = TestPlayer.Password });
        var otherDevice = (await ApiFactory.Ok(login)).GetProperty("token").GetString()!;

        var mine = (await p.PostOk("/api/v1/me/sessions/end-others")).GetProperty("token").GetString()!;

        Assert.Equal(HttpStatusCode.OK, await p.Status(Me, mine));
        Assert.Equal(HttpStatusCode.Unauthorized, await p.Status(Me, otherDevice));
        Assert.Equal(HttpStatusCode.Unauthorized, await p.Status(Me, p.Token));
        Assert.Equal(HttpStatusCode.Unauthorized, (await p.Post("/api/v1/auth/refresh", token: otherDevice)).StatusCode);
    }

    [Fact]
    public async Task PasswordChangeKeepsThisDeviceAndEndsTheOldToken()
    {
        var p = await api.NewPlayer();
        var result = await p.PostOk("/api/v1/me/password", new { currentPassword = TestPlayer.Password, newPassword = "newpassword456" });
        var fresh = result.GetProperty("token").GetString()!;
        Assert.Equal(HttpStatusCode.OK, await p.Status(Me, fresh));
        Assert.Equal(HttpStatusCode.Unauthorized, await p.Status(Me));
    }

    [Fact]
    public async Task BanEndsSessionsAndUnbanNeedsAFreshLogin()
    {
        var p = await api.NewPlayer();
        var admin = await api.NewPlayer();
        await api.Db(async db => (await db.Players.SingleAsync(x => x.Username == admin.Username)).IsAdmin = true);
        var id = await p.Id();

        await ApiFactory.Ok(await admin.Put($"/api/v1/admin/players/{id}", new { banned = true }));
        Assert.Equal(HttpStatusCode.Unauthorized, await p.Status(Me));

        await ApiFactory.Ok(await admin.Put($"/api/v1/admin/players/{id}", new { banned = false }));
        Assert.Equal(HttpStatusCode.Unauthorized, await p.Status(Me));
        var login = await api.Anonymous().PostAsJsonAsync("/api/v1/auth/login", new { identifier = p.Username, password = TestPlayer.Password });
        var fresh = (await ApiFactory.Ok(login)).GetProperty("token").GetString()!;
        Assert.Equal(HttpStatusCode.OK, await p.Status(Me, fresh));

        await ApiFactory.Ok(await admin.Post($"/api/v1/admin/players/{id}/password", new { password = "adminreset789" }));
        Assert.Equal(HttpStatusCode.Unauthorized, await p.Status(Me, fresh));
    }

    [Fact]
    public async Task WrongPasswordIsAPlain401()
    {
        var p = await api.NewPlayer();
        var response = await api.Anonymous().PostAsJsonAsync("/api/v1/auth/login", new { identifier = p.Username, password = "not-the-password" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
