using System.Net;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class WorldApiTests(ApiFactory api)
{
    private async Task<TestPlayer> Admin()
    {
        var admin = await api.NewPlayer();
        await api.Db(async db => (await db.Players.SingleAsync(x => x.Username == admin.Username)).IsAdmin = true);
        return admin;
    }

    [Fact]
    public async Task TheWorldHasEveryBuildingWithTheTowerAtTheTop()
    {
        var world = await ApiFactory.Ok(await api.Anonymous().GetAsync("/api/v1/world"));
        var buildings = world.GetProperty("buildings").EnumerateArray().ToList();
        foreach (var key in new[] { "tower", "arena", "forge", "market", "hall", "tavern", "quests", "library", "shrine", "armory", "training" })
            Assert.Contains(buildings, b => b.GetProperty("key").GetString() == key);
        var towerY = buildings.Single(b => b.GetProperty("key").GetString() == "tower").GetProperty("y").GetInt32();
        Assert.All(buildings, b => Assert.True(b.GetProperty("y").GetInt32() >= towerY));
    }

    [Fact]
    public async Task AnAdminCanMoveAndRenameABuilding()
    {
        var admin = await Admin();
        try
        {
            var saved = await ApiFactory.Ok(await admin.Put("/api/v1/admin/world", new { buildings = new[] { new { key = "forge", name = "Ember Forge", x = 300, y = 600, size = 280 } } }));
            var forge = saved.GetProperty("buildings").EnumerateArray().Single(b => b.GetProperty("key").GetString() == "forge");
            Assert.Equal("Ember Forge", forge.GetProperty("name").GetString());
            Assert.Equal(300, forge.GetProperty("x").GetInt32());
            Assert.Equal("forge", forge.GetProperty("opens").GetString());   // where it leads never changes

            // A place can be taken off the map and put back.
            var hidden = await ApiFactory.Ok(await admin.Put("/api/v1/admin/world", new { buildings = new[] { new { key = "shrine", hidden = true } } }));
            Assert.True(hidden.GetProperty("buildings").EnumerateArray().Single(b => b.GetProperty("key").GetString() == "shrine").GetProperty("hidden").GetBoolean());

            var world = await ApiFactory.Ok(await api.Anonymous().GetAsync("/api/v1/world"));
            Assert.Contains(world.GetProperty("buildings").EnumerateArray(), b => b.GetProperty("name").GetString() == "Ember Forge");

            Assert.Equal(HttpStatusCode.BadRequest, (await admin.Put("/api/v1/admin/world", new { buildings = new[] { new { key = "forge", x = 5000 } } })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.Put("/api/v1/admin/world", new { buildings = new[] { new { key = "castle", x = 10 } } })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await (await api.NewPlayer()).Put("/api/v1/admin/world", new { buildings = Array.Empty<object>() })).StatusCode);
        }
        finally
        {
            // Other tests read the default layout.
            await api.Db(async db => await db.GameSettings.Where(x => x.Key == "World.Layout").ExecuteDeleteAsync());
        }
    }
}
