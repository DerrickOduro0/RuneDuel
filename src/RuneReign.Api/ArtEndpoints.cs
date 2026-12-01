using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;

namespace RuneReign.Api;

// A picture an admin uploaded for one thing in the game: a material, a talisman, a class, a Shade, a mode, a
// background... Items keep using their own Image column (ItemDefinition.Image) so older uploads stay where they are.
public sealed class ArtAsset
{
    public string Kind { get; set; } = "";
    public string Key { get; set; } = "";
    public string Image { get; set; } = "";
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public static class ArtEndpoints
{
    // Backgrounds are big pictures shown behind whole screens, so they may be larger than icons.
    private const long MaxSceneBytes = 3 * 1024 * 1024;

    public sealed record ArtEntry(string Key, string Name, string Icon, string Image);
    public sealed record ArtKind(string Kind, string Label, string Hint, IReadOnlyList<ArtEntry> Entries);

    // Fixed things that are not rows in a table.
    private static readonly (string Key, string Name, string Icon)[] Scenes =
    [
        ("world", "World map (your painted home scene)", "⛰"), ("home", "Home screen", "⌂"), ("arena", "Battle select", "⚔"), ("duel", "Duel table", "✦"),
        ("tower", "The Tower", "♜"), ("victory", "Victory", "♕"), ("defeat", "Defeat", "☠"),
        ("login", "Sign-in screen", "✉"), ("market", "Market", "⚖"), ("forge", "Forge", "⚒")
    ];
    private static readonly (string Key, string Name, string Icon)[] Currencies =
        [("coins", "Gold coins", "●"), ("gems", "Gems", "◆"), ("xp", "Experience", "★"), ("lp", "League points", "▲")];
    private static readonly (string Key, string Name, string Icon)[] Shades =
        [(ShadeBot.Easy, "Easy Shade", "☾"), (ShadeBot.Hard, "Hard Shade", "☾"), (ShadeBot.Master, "Master Shade", "☾"), (ShadeBot.Tutorial, "Tutorial Shade", "☾")];

    public static readonly string[] Kinds = ["building", "item", "material", "talisman", "class", "rune", "shade", "floor", "mode", "league", "state", "spell", "quest", "chapter", "slot", "currency", "scene"];

    public static bool IsKind(string kind) => Kinds.Contains(kind);

    // Every thing that can have a picture, with the picture it has now (empty when none).
    public static async Task<List<ArtKind>> Catalog(RuneDbContext db)
    {
        var art = await db.ArtAssets.AsNoTracking().ToListAsync();
        string Pic(string kind, string key) => art.FirstOrDefault(x => x.Kind == kind && x.Key == key)?.Image ?? "";
        ArtEntry E(string kind, string key, string name, string icon) => new(key, name, icon, Pic(kind, key));

        var items = await db.Items.AsNoTracking().OrderBy(x => x.Kind).ThenBy(x => x.Name).ToListAsync();
        var materials = await db.Materials.AsNoTracking().OrderBy(x => x.SortOrder).ToListAsync();
        var talismans = await db.Talismans.AsNoTracking().OrderBy(x => x.SortOrder).ToListAsync();
        var classes = await db.GameClasses.AsNoTracking().OrderBy(x => x.SortOrder).ToListAsync();
        var runes = await db.ClassRunes.AsNoTracking().OrderBy(x => x.ClassName).ThenBy(x => x.SortOrder).ToListAsync();
        var modes = await db.ArenaModes.AsNoTracking().OrderBy(x => x.SortOrder).ToListAsync();
        var leagues = await db.LeagueTiers.AsNoTracking().OrderBy(x => x.Number).ToListAsync();
        var states = await db.CombatStates.AsNoTracking().OrderBy(x => x.SortOrder).ToListAsync();
        var spells = await db.SpellForms.AsNoTracking().OrderBy(x => x.Face).ToListAsync();
        var quests = await db.Objectives.AsNoTracking().OrderBy(x => x.SortOrder).ToListAsync();
        var floors = await db.TowerFloors.AsNoTracking().OrderBy(x => x.Number).ToListAsync();
        var chapters = await db.StoryChapters.AsNoTracking().OrderBy(x => x.Number).ToListAsync();
        var slots = await db.EquipmentSlots.AsNoTracking().OrderBy(x => x.SortOrder).ToListAsync();

        return
        [
            new("building", "World buildings", "Each building on the home world. Transparent PNG, drawn standing on its spot; move buildings on the World tab.",
                WorldMap.Load(db).Buildings.Select(x => E("building", x.Key, x.Name, "⌂")).ToList()),
            new("item", "Gear", "Helmets, robes, wands and the rest of the gear players wear. Square pictures fit best (512 × 512, transparent PNG).",
                items.Select(x => new ArtEntry(x.Key, x.Name, x.Icon, x.Image)).ToList()),
            new("material", "Materials", "Ores, hides, crystals and everything else used in the Forge.",
                materials.Select(x => E("material", x.Key, x.Name, x.Icon)).ToList()),
            new("talisman", "Talismans", "Replaces the paper slip. Tall pictures fit best (about 300 × 512, transparent PNG).", talismans.Select(x => E("talisman", x.Key, x.Name, x.Icon)).ToList()),
            new("class", "Classes", "Shown on class cards and next to players.", classes.Select(x => E("class", Slug(x.Name), x.Name, "✦")).ToList()),
            new("rune", "Runes", "Each class's runes, shown on the rune die.",
                runes.Select(x => E("rune", RuneKey(x.ClassName, x.Name), $"{x.ClassName}: {x.Name}", x.Symbol)).ToList()),
            new("shade", "Shades", "Portraits for the practice opponents.", Shades.Select(x => E("shade", x.Key, x.Name, x.Icon)).ToList()),
            new("floor", "Tower floors", "One picture per floor of the Tower. Build new floors on the Tower tab.",
                floors.Select(f => E("floor", f.Number.ToString(), $"Floor {f.Number}: {f.Name}", f.Number.ToString())).ToList()),
            new("mode", "Battle modes", "Tile art on the battle select screen.", modes.Select(x => E("mode", x.Key, x.Title, x.Icon)).ToList()),
            new("league", "League crests", "", leagues.Select(x => E("league", x.Number.ToString(), x.Name, "◇")).ToList()),
            new("state", "Combat states", "", states.Select(x => E("state", Slug(x.Name), x.Name, "◎")).ToList()),
            new("spell", "Spell forms", "", spells.Select(x => E("spell", Slug(x.Name), x.Name, x.Face.ToString())).ToList()),
            new("quest", "Quests and rewards", "", quests.Select(x => E("quest", x.Key, x.Name, "❖")).ToList()),
            new("chapter", "Story chapters", "", chapters.Select(x => E("chapter", x.Number.ToString(), $"Chapter {x.Number}: {x.Title}", "❧")).ToList()),
            new("slot", "Gear slots", "Shown in empty slots on the character screen.", slots.Select(x => E("slot", x.Key, x.Name, "▢")).ToList()),
            new("currency", "Currencies", "", Currencies.Select(x => E("currency", x.Key, x.Name, x.Icon)).ToList()),
            new("scene", "Backgrounds", "Full-screen pictures behind each screen. Up to 3 MB.", Scenes.Select(x => E("scene", x.Key, x.Name, x.Icon)).ToList())
        ];
    }

    public static string Slug(string value) => Regex.Replace(value.Trim().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
    public static string RuneKey(string className, string rune) => $"{Slug(className)}.{Slug(rune)}";

    public static void MapArtEndpoints(this WebApplication app, RouteGroupBuilder admin)
    {
        // Every uploaded picture, as { kind: { key: url } }. Public: the sign-in screen uses backgrounds too.
        app.MapGet("/api/v1/art", async (RuneDbContext db, HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "public, max-age=60";
            var result = Kinds.ToDictionary(k => k, _ => new Dictionary<string, string>());
            foreach (var a in await db.ArtAssets.AsNoTracking().ToListAsync())
                if (result.TryGetValue(a.Kind, out var map) && a.Image.Length > 0) map[a.Key] = a.Image;
            foreach (var i in await db.Items.AsNoTracking().Where(x => x.Image != "").Select(x => new { x.Key, x.Image }).ToListAsync())
                result["item"][i.Key] = i.Image;
            return Results.Ok(result);
        });

        admin.MapGet("/art", async (RuneDbContext db) => Results.Ok(await Catalog(db)));

        admin.MapPost("/art/{kind}/{key}", async (string kind, string key, HttpRequest request, RuneDbContext db) =>
        {
            var entry = await Find(db, kind, key);
            if (entry is null) return Error("not_found", "Nothing with that name can take a picture.", 404);
            var upload = await AdminEndpoints.ReadImage(request, kind == "scene" ? MaxSceneBytes : AdminEndpoints.MaxImageBytes);
            if (upload.Error is not null) return upload.Error;
            var name = $"{kind}-{Slug(key)}-{DateTime.UtcNow:yyyyMMddHHmmssfff}{upload.Extension}";
            db.UploadedFiles.Add(new UploadedFile { Name = name, ContentType = AdminEndpoints.ContentTypeFor(upload.Extension!), Data = upload.Bytes!, CreatedAtUtc = DateTime.UtcNow });
            var url = $"/api/v1/files/{name}";
            await SetImage(db, kind, key, url);
            await db.SaveChangesAsync();
            return Results.Ok(new { kind, key, image = url });
        }).DisableAntiforgery();

        admin.MapDelete("/art/{kind}/{key}", async (string kind, string key, RuneDbContext db) =>
        {
            if (await Find(db, kind, key) is null) return Error("not_found", "Nothing with that name can take a picture.", 404);
            await SetImage(db, kind, key, "");
            await db.SaveChangesAsync();
            return Results.Ok(new { kind, key, image = "" });
        });
    }

    private static async Task<ArtEntry?> Find(RuneDbContext db, string kind, string key)
    {
        if (!IsKind(kind)) return null;
        var group = (await Catalog(db)).First(x => x.Kind == kind);
        return group.Entries.FirstOrDefault(x => x.Key == key);
    }

    // Replaces the picture, deleting the file it used before so old pictures do not fill the database.
    private static async Task SetImage(RuneDbContext db, string kind, string key, string url)
    {
        if (kind == "item")
        {
            var item = (await db.Items.FindAsync(key))!;
            await AdminEndpoints.RemoveStoredFile(db, item.Image);
            item.Image = url;
            return;
        }
        var row = await db.ArtAssets.FindAsync(kind, key);
        if (row is not null) await AdminEndpoints.RemoveStoredFile(db, row.Image);
        if (url.Length == 0) { if (row is not null) db.ArtAssets.Remove(row); return; }
        if (row is null) db.ArtAssets.Add(new ArtAsset { Kind = kind, Key = key, Image = url });
        else { row.Image = url; row.UpdatedAtUtc = DateTime.UtcNow; }
    }

    private static IResult Error(string code, string message, int status) => Results.Json(new { error = new { code, message } }, statusCode: status);
}
