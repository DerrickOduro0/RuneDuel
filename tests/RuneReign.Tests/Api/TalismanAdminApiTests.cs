using System.Net;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class TalismanAdminApiTests(ApiFactory api)
{
    private async Task<TestPlayer> Admin()
    {
        var admin = await api.NewPlayer();
        await api.Db(async db => (await db.Players.SingleAsync(x => x.Username == admin.Username)).IsAdmin = true);
        return admin;
    }

    private static string Unique(string name) => $"{name} {Guid.NewGuid().ToString("N")[..6]}";

    [Fact]
    public async Task AnAdminCanMakeATalismanThatFollowsABuiltInRule()
    {
        var admin = await Admin();
        var name = Unique("Frost Charm");
        var made = await ApiFactory.Ok(await admin.Post("/api/v1/admin/talismans", new { name, rule = Talismans.LuckyKnot }));
        var key = made.GetProperty("key").GetString()!;
        Assert.Equal(Talismans.LuckyKnot, made.GetProperty("rule").GetString());
        Assert.False(made.GetProperty("enabled").GetBoolean());   // off until the admin finishes it

        // Give it its own numbers and turn it on.
        var saved = await ApiFactory.Ok(await admin.Put($"/api/v1/admin/talismans/{key}", new
        {
            icon = "ᛁ", effect = "Your first 3 rerolls each duel are free.", charges = 3, startHp = 27, enabled = true
        }));
        Assert.Equal(3, saved.GetProperty("rules").GetProperty("charges").GetInt32());
        Assert.Equal(27, saved.GetProperty("rules").GetProperty("startHp").GetInt32());

        // The duel code now knows how it plays.
        Assert.Equal(Talismans.LuckyKnot, Talismans.RuleOf(key));
        Assert.Equal(3, Talismans.Charges(key));
        Assert.True(Talismans.RerollIsFree(new TalismanState(key, Uses: 2)));
        Assert.False(Talismans.RerollIsFree(new TalismanState(key, Uses: 3)));

        // Players see it in the shop with its symbol.
        var realm = await (await api.NewPlayer()).GetOk("/api/v1/realm");
        var listed = realm.GetProperty("talismans").EnumerateArray().Single(t => t.GetProperty("key").GetString() == key);
        Assert.Equal("ᛁ", listed.GetProperty("icon").GetString());
        Assert.Equal(3, listed.GetProperty("charges").GetInt32());
    }

    [Fact]
    public async Task BadNumbersAndUnknownRulesAreRefused()
    {
        var admin = await Admin();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Post("/api/v1/admin/talismans", new { name = Unique("Nothing"), rule = "made-up" })).StatusCode);
        var key = (await ApiFactory.Ok(await admin.Post("/api/v1/admin/talismans", new { name = Unique("Ember Twin"), rule = Talismans.TwinMark }))).GetProperty("key").GetString();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Put($"/api/v1/admin/talismans/{key}", new { charges = 9 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Put($"/api/v1/admin/talismans/{key}", new { startHp = 40 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Put($"/api/v1/admin/talismans/{key}", new { manaCost = -1 })).StatusCode);
    }

    [Fact]
    public async Task OnlyAnUnownedMadeTalismanCanBeDeleted()
    {
        var admin = await Admin();
        Assert.Equal(HttpStatusCode.Conflict, (await admin.Delete($"/api/v1/admin/talismans/{Talismans.LuckyKnot}")).StatusCode);

        var key = (await ApiFactory.Ok(await admin.Post("/api/v1/admin/talismans", new { name = Unique("Short Lived"), rule = Talismans.IronSeal }))).GetProperty("key").GetString()!;
        await ApiFactory.Ok(await admin.Delete($"/api/v1/admin/talismans/{key}"));
        Assert.False(Talismans.IsKnown(key));
        await api.Db(async db => Assert.False(await db.Talismans.AnyAsync(x => x.Key == key)));
    }

    [Fact]
    public async Task AnAdminCanChangeAMaterialsSymbolAndName()
    {
        var admin = await Admin();
        var forge = await admin.GetOk("/api/v1/admin/forge");
        var material = forge.GetProperty("materials")[0].GetProperty("key").GetString();
        var saved = await ApiFactory.Ok(await admin.Put($"/api/v1/admin/materials/{material}", new { icon = "⛏", name = "Deep Iron" }));
        Assert.Equal("⛏", saved.GetProperty("icon").GetString());
        Assert.Equal("Deep Iron", saved.GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Put($"/api/v1/admin/materials/{material}", new { icon = "" })).StatusCode);
        var player = await api.NewPlayer();
        Assert.Equal(HttpStatusCode.Forbidden, (await player.Put($"/api/v1/admin/materials/{material}", new { icon = "x" })).StatusCode);
    }
}
