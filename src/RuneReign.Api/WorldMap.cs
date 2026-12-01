using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace RuneReign.Api;

// One place on the home world. X and Y are thousandths of the map's width and height (0-1000 each), so a place
// stays on its spot whatever size the uploaded map picture is. Y is where the place stands: a drawn building is
// drawn upward from it; on an uploaded picture the badge and name plate sit there. Size is a drawn building's
// width in thousandths of the map width. Opens names the part of the game a tap opens. Hidden leaves it off the map.
public sealed record WorldBuilding(string Key, string Name, string Opens, int X, int Y, int Size, bool Hidden = false);
public sealed record WorldLayout(int Width, int Height, List<WorldBuilding> Buildings);
public sealed record WorldBuildingEdit(string Key, string? Name, int? X, int? Y, int? Size, bool? Hidden = null);
public sealed record WorldLayoutEdit(List<WorldBuildingEdit> Buildings);

// The home world: a tall map the player drags around, with the Tower at the far top.
// The admin moves and renames buildings; the layout is kept as a game setting so no migration is needed.
public static class WorldMap
{
    public const string SettingKey = "World.Layout";
    // Positions are thousandths of the map in both directions.
    public const int Width = 1000;
    public const int Height = 1000;

    // The places, pinned where the built-in map picture (frontend/public/world/default-map.jpg) shows them.
    // Library, Old Shrine and Tavern are not in that picture, so they start hidden.
    public static readonly WorldBuilding[] Defaults =
    [
        new("tower", "The Tower", "tower", 506, 224, 340),
        new("library", "Library", "codex", 215, 435, 220, Hidden: true),
        new("hall", "Hall of Fame", "rankings", 514, 511, 260),
        new("shrine", "Old Shrine", "story", 500, 546, 190, Hidden: true),
        new("training", "Training Ground", "practice", 842, 641, 200),
        new("forge", "Forge", "forge", 248, 435, 250),
        new("market", "Market", "shop", 226, 641, 260),
        new("tavern", "Tavern", "friends", 225, 812, 230, Hidden: true),
        new("quests", "Quest Board", "quests", 838, 869, 170),
        new("armory", "Armory", "inventory", 292, 854, 210),
        new("arena", "Arena", "arena", 830, 483, 360)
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
            ? d with { Name = string.IsNullOrWhiteSpace(s.Name) ? d.Name : s.Name, X = Math.Clamp(s.X, 0, Width), Y = Math.Clamp(s.Y, 0, Height), Size = s.Size, Hidden = s.Hidden }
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
                if (change.Hidden is bool hidden) b = b with { Hidden = hidden };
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
