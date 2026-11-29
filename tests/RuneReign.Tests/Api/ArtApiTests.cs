using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class ArtApiTests(ApiFactory api)
{
    // The smallest thing the server accepts as a PNG: the signature and a few more bytes.
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

    private async Task<TestPlayer> Admin()
    {
        var admin = await api.NewPlayer();
        await api.Db(async db => (await db.Players.SingleAsync(x => x.Username == admin.Username)).IsAdmin = true);
        return admin;
    }

    private static JsonElement Group(JsonElement catalog, string kind) =>
        catalog.EnumerateArray().Single(x => x.GetProperty("kind").GetString() == kind);

    [Fact]
    public async Task TheCatalogListsEveryKindOfThing()
    {
        var catalog = await (await Admin()).GetOk("/api/v1/admin/art");
        foreach (var kind in new[] { "item", "material", "talisman", "class", "shade", "floor", "mode", "league", "scene" })
            Assert.NotEmpty(Group(catalog, kind).GetProperty("entries").EnumerateArray());
    }

    [Fact]
    public async Task AMaterialPictureShowsUpForPlayersAndCanBeRemoved()
    {
        var admin = await Admin();
        var material = Group(await admin.GetOk("/api/v1/admin/art"), "material").GetProperty("entries")[0].GetProperty("key").GetString();

        var saved = await ApiFactory.Ok(await admin.Upload($"/api/v1/admin/art/material/{material}", Png, "ore.png"));
        var url = saved.GetProperty("image").GetString()!;
        Assert.StartsWith("/api/v1/files/material-", url);

        var player = await api.NewPlayer();
        Assert.Equal(url, (await player.GetOk("/api/v1/art")).GetProperty("material").GetProperty(material!).GetString());
        Assert.Equal(HttpStatusCode.OK, await player.Status(url));

        await ApiFactory.Ok(await admin.Delete($"/api/v1/admin/art/material/{material}"));
        Assert.False((await player.GetOk("/api/v1/art")).GetProperty("material").TryGetProperty(material!, out _));
        Assert.Equal(HttpStatusCode.NotFound, await player.Status(url));   // the old file is deleted too
    }

    [Fact]
    public async Task ReplacingAPictureDeletesTheOldFile()
    {
        var admin = await Admin();
        var first = (await ApiFactory.Ok(await admin.Upload("/api/v1/admin/art/scene/home", Png, "a.png"))).GetProperty("image").GetString()!;
        var second = (await ApiFactory.Ok(await admin.Upload("/api/v1/admin/art/scene/home", Png, "b.png"))).GetProperty("image").GetString()!;
        Assert.NotEqual(first, second);
        Assert.Equal(HttpStatusCode.NotFound, await admin.Status(first));
        Assert.Equal(HttpStatusCode.OK, await admin.Status(second));
    }

    [Fact]
    public async Task ItemPicturesStillLiveOnTheItem()
    {
        var admin = await Admin();
        var item = Group(await admin.GetOk("/api/v1/admin/art"), "item").GetProperty("entries")[0].GetProperty("key").GetString()!;
        var url = (await ApiFactory.Ok(await admin.Upload($"/api/v1/admin/art/item/{item}", Png, "i.png"))).GetProperty("image").GetString();
        await api.Db(async db => Assert.Equal(url, (await db.Items.SingleAsync(x => x.Key == item)).Image));
        Assert.Equal(url, (await admin.GetOk("/api/v1/art")).GetProperty("item").GetProperty(item).GetString());
        await ApiFactory.Ok(await admin.Delete($"/api/v1/admin/art/item/{item}"));
    }

    [Fact]
    public async Task UnknownThingsAndNonImagesAreRefused()
    {
        var admin = await Admin();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Upload("/api/v1/admin/art/material/no-such-thing", Png, "x.png")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Upload("/api/v1/admin/art/weapon/iron-ore", Png, "x.png")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Upload("/api/v1/admin/art/scene/home", "not a picture"u8.ToArray(), "x.png")).StatusCode);
    }

    [Fact]
    public async Task PlayersCannotUpload()
    {
        var player = await api.NewPlayer();
        Assert.NotEqual(HttpStatusCode.OK, (await player.Upload("/api/v1/admin/art/scene/home", Png, "x.png")).StatusCode);
    }
}
