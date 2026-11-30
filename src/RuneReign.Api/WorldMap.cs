using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace RuneReign.Api;

// One building on the home world. X and Y are map units (the map is Width x Height); Y is where the building
// stands (its bottom edge), so it is drawn upward from there. Size is the building's width in map units.
// Opens names the part of the game a tap opens.
public sealed record WorldBuilding(string Key, string Name, string Opens, int X, int Y, int Size);
public sealed record WorldLayout(int Width, int Height, List<WorldBuilding> Buildings);
public sealed record WorldBuildingEdit(string Key, string? Name, int? X, int? Y, int? Size);
public sealed record WorldLayoutEdit(List<WorldBuildingEdit> Buildings);

// The home world: a tall map the player drags around, with the Tower at the far top.
// The admin moves and renames buildings; the layout is kept as a game setting so no migration is needed.
public static class WorldMap
{
    public const string SettingKey = "World.Layout";
    public const int Width = 1000;
    public const int Height = 2600;

    // The buildings, from the top of the world to the bottom (where the player starts).
    public static readonly WorldBuilding[] Defaults =
    [
        new("tower", "The Tower", "tower", 500, 840, 340),
        new("library", "Library", "codex", 215, 1130, 220),
        new("hall", "Hall of Ranks", "rankings", 780, 1210, 260),
        new("shrine", "Old Shrine", "story", 500, 1420, 190),
        new("forge", "Forge", "forge", 235, 1700, 250),
        new("market", "Market", "shop", 770, 1760, 260),
        new("tavern", "Tavern", "friends", 225, 2110, 230),
        new("quests", "Quest Board", "quests", 790, 2140, 170),
        new("armory", "Armory", "inventory", 150, 2440, 210),
        new("arena", "Arena", "arena", 520, 2470, 360)
    ];

    public static WorldLayout Load(RuneDbContext db)
    {
        var raw = db.GameSettings.AsNoTracking().Where(x => x.Key == SettingKey).Select(x => x.Value).FirstOrDefault();
        return Merge(Parse(raw));
    }

    private static List<WorldBuilding> Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return [];
        try { return JsonSerializer.Deserialize<List<WorldBuilding>>(raw, JsonOptions) ?? []; }
        catch (JsonException) { return []; }
    }

    // Every default building is always there: a saved layout keeps its own positions and names,
    // and a building added to the game later appears at its default spot.
    private static WorldLayout Merge(List<WorldBuilding> saved) =>
        new(Width, Height, Defaults.Select(d => saved.FirstOrDefault(s => s.Key == d.Key) is { } s
            ? d with { Name = string.IsNullOrWhiteSpace(s.Name) ? d.Name : s.Name, X = s.X, Y = s.Y, Size = s.Size }
            : d).ToList());

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static void MapWorldEndpoints(this WebApplication app, RouteGroupBuilder admin)
    {
        app.MapGet("/api/v1/world", (RuneDbContext db, HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "public, max-age=60";
            return Results.Ok(Load(db));
        });

        admin.MapGet("/world", (RuneDbContext db) => Results.Ok(Load(db)));

        admin.MapPut("/world", async (WorldLayoutEdit edit, RuneDbContext db) =>
        {
            var layout = Load(db);
            var buildings = layout.Buildings.ToDictionary(x => x.Key);
            foreach (var change in edit.Buildings ?? [])
            {
                if (!buildings.TryGetValue(change.Key, out var b)) return Error("unknown_building", $"There is no building called {change.Key}.", 400);
                if (change.Name is not null)
                {
                    var name = change.Name.Trim();
                    if (name.Length is < 1 or > 30) return Error("invalid_name", "A building name is 1 to 30 characters.", 400);
                    b = b with { Name = name };
                }
                if (change.X is int x) { if (x is < 0 or > Width) return Error("invalid_position", "A building must stay on the map.", 400); b = b with { X = x }; }
                if (change.Y is int y) { if (y is < 0 or > Height) return Error("invalid_position", "A building must stay on the map.", 400); b = b with { Y = y }; }
                if (change.Size is int size) { if (size is < 80 or > 600) return Error("invalid_size", "A building is 80 to 600 map units wide.", 400); b = b with { Size = size }; }
                buildings[change.Key] = b;
            }
            var json = JsonSerializer.Serialize(buildings.Values.ToList(), JsonOptions);
            var row = await db.GameSettings.FindAsync(SettingKey);
            if (row is null) db.GameSettings.Add(new GameSetting { Key = SettingKey, Value = json, Description = "Where each building stands on the home world. Edit it on the admin World tab." });
            else row.Value = json;
            await db.SaveChangesAsync();
            return Results.Ok(Load(db));
        });
    }

    private static IResult Error(string code, string message, int status) => Results.Json(new { error = new { code, message } }, statusCode: status);
}
