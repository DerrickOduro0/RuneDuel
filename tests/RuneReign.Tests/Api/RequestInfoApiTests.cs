using System.Net;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class RequestInfoApiTests(ApiFactory api)
{
    [Fact]
    public async Task AdminsCanSeeWhatTheServerMakesOfTheirAddress()
    {
        var admin = await api.NewPlayer();
        await api.Db(async db => (await db.Players.SingleAsync(x => x.Username == admin.Username)).IsAdmin = true);

        var info = await admin.GetOk("/api/v1/admin/request-info");

        // The test server sets no proxy secret, so the address comes from X-Forwarded-For as before.
        Assert.False(info.GetProperty("proxySecretSet").GetBoolean());
        Assert.False(info.GetProperty("cameThroughProxy").GetBoolean());
        var forwarded = info.GetProperty("xForwardedFor").GetString()!;
        Assert.Equal(forwarded.Split(',')[0].Trim(), info.GetProperty("rateLimitAddress").GetString());
        Assert.True(info.GetProperty("clientIpHeaders").TryGetProperty("CF-Connecting-IP", out _));
    }

    [Fact]
    public async Task PlayersCannotSeeIt()
    {
        var player = await api.NewPlayer();
        Assert.NotEqual(HttpStatusCode.OK, await player.Status("/api/v1/admin/request-info"));
    }
}
