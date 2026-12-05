using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

public sealed record PlayerReportRequest(string? Reason, string? Note);

// Keeps rude words out of names and mottos, and lets players report each other to the admins.
public static class Moderation
{
    public static readonly (string Key, string Value, string Description)[] SettingRows =
    [
        ("BlockedWords", "", "Extra words not allowed in usernames or mottos, separated by commas. Matched anywhere, ignoring capitals and look-alike numbers (0 for o, 1 for i...). The built-in list already covers common swear words and slurs.")
    ];

    public static readonly string[] Reasons = ["name", "cheating", "abuse", "other"];
    private const int MaxNote = 300;
    private const int MaxReportsPerDay = 10;

    // Blocked wherever they appear, even inside a longer name: these are rare inside harmless words.
    private static readonly string[] Anywhere =
    [
        "fuck", "shit", "cunt", "nigger", "nigga", "faggot", "fagot", "bitch", "whore", "slut", "hitler", "paedo", "porn",
        "penis", "vagina", "retard", "kike", "tranny", "dildo", "twat", "bollock", "jizz", "kkk", "pussy", "bastard", "molest",
        "incest", "beastial", "cocksuck", "blowjob", "handjob", "milf", "motherf"
    ];
    // Blocked only as a whole word (between underscores or numbers), so "Classy", "Cockatoo" and "Scunthorpe"-style names pass.
    private static readonly HashSet<string> WholeWord =
    [
        "ass", "arse", "dick", "cock", "cum", "anal", "anus", "spic", "chink", "fag", "fags", "tit", "tits", "sex", "sexy", "hoe", "hoes",
        "nig", "coon", "gook", "wop", "homo", "dyke", "piss", "boob", "boobs", "nude", "nudes", "rape", "raped", "rapist", "pedo",
        "nazi", "nazis", "wank", "wanker"
    ];
    // Names that could pass for the game's staff, plus the prefix used for deleted accounts.
    private static readonly string[] Reserved = ["admin", "moderator", "support", "official", "runeduel", "staff", "system", "gamemaster"];

    // Lower case, look-alike numbers and symbols turned into letters.
    private static string Fold(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var raw in text.ToLowerInvariant())
            sb.Append(raw switch { '0' => 'o', '1' => 'i', '!' => 'i', '|' => 'i', '3' => 'e', '4' => 'a', '@' => 'a', '5' => 's', '$' => 's', '7' => 't', '8' => 'b', '9' => 'g', _ => raw });
        return sb.ToString();
    }

    // The first blocked word found in the text, or null when it is fine.
    public static async Task<string?> BlockedWordIn(RuneDbContext db, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var folded = Fold(text);
        var lettersOnly = new string(folded.Where(char.IsLetter).ToArray());
        var extra = (await db.GameSettings.AsNoTracking().Where(x => x.Key == "BlockedWords").Select(x => x.Value).FirstOrDefaultAsync() ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Fold).Where(x => x.Length > 0);
        foreach (var word in Anywhere.Concat(extra))
            if (lettersOnly.Contains(word, StringComparison.Ordinal)) return word;
        // Words are what sits between spaces, underscores and punctuation once look-alike numbers are letters again.
        var words = new List<string>();
        var current = new StringBuilder();
        foreach (var ch in folded)
        {
            if (char.IsLetter(ch)) current.Append(ch);
            else { if (current.Length > 0) words.Add(current.ToString()); current.Clear(); }
        }
        if (current.Length > 0) words.Add(current.ToString());
        words.Add(lettersOnly);
        return words.FirstOrDefault(WholeWord.Contains);
    }

    public static async Task<string?> UsernameProblem(RuneDbContext db, string name)
    {
        var folded = Fold(name);
        var letters = new string(folded.Where(char.IsLetter).ToArray());
        // Starting or ending with a staff word ("AdminBob", "Rune_Support") is reserved; "Badminton" is fine.
        if (folded.StartsWith("gone_") || Reserved.Any(r => letters.StartsWith(r) || letters.EndsWith(r)))
            return "That name is reserved. Pick another.";
        return await BlockedWordIn(db, name) is null ? null : "That name is not allowed. Pick another.";
    }

    public static void MapModeration(this WebApplication app, RouteGroupBuilder admin)
    {
        app.MapPost("/api/v1/players/{username}/report", async (string username, PlayerReportRequest body, ClaimsPrincipal user, RuneDbContext db) =>
        {
            var reporter = await CurrentPlayer(user, db);
            if (reporter is null) return ApiError("not_found", "Player not found.", 404);
            var name = username.Trim().ToLowerInvariant();
            var target = await db.Players.FirstOrDefaultAsync(x => x.Username.ToLower() == name && x.DeletedAtUtc == null);
            if (target is null) return ApiError("not_found", "No player has that name.", 404);
            if (target.Id == reporter.Id) return ApiError("self", "You cannot report yourself.", 400);
            var reason = (body.Reason ?? "").Trim().ToLowerInvariant();
            if (!Reasons.Contains(reason)) return ApiError("validation_error", "Choose a reason.", 400);
            var note = (body.Note ?? "").Trim();
            if (note.Length > MaxNote) note = note[..MaxNote];
            var thanks = Results.Ok(new { reported = true, message = "Thanks. An admin will take a look." });
            // A second report about the same player while the first is still open only updates it.
            var open = await db.PlayerReports.FirstOrDefaultAsync(x => x.ReporterId == reporter.Id && x.ReportedId == target.Id && x.ResolvedAtUtc == null);
            if (open is not null)
            {
                open.Reason = reason;
                if (note.Length > 0) open.Note = note;
                await db.SaveChangesAsync();
                return thanks;
            }
            var since = DateTime.UtcNow.AddDays(-1);
            if (await db.PlayerReports.CountAsync(x => x.ReporterId == reporter.Id && x.CreatedAtUtc >= since) >= MaxReportsPerDay)
                return ApiError("too_many", "You have sent a lot of reports today. Try again tomorrow.", 429);
            db.PlayerReports.Add(new PlayerReport { Id = Guid.NewGuid(), ReporterId = reporter.Id, ReportedId = target.Id, Reason = reason, Note = note, CreatedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
            return thanks;
        }).RequireAuthorization();

        admin.MapGet("/reports", async (bool? closed, RuneDbContext db) =>
        {
            var query = db.PlayerReports.AsNoTracking().Where(x => closed == true ? x.ResolvedAtUtc != null : x.ResolvedAtUtc == null);
            var rows = await query.OrderByDescending(x => x.CreatedAtUtc).Take(200).ToListAsync();
            var ids = rows.SelectMany(x => new[] { x.ReporterId, x.ReportedId }).Distinct().ToList();
            var people = await db.Players.AsNoTracking().Where(x => ids.Contains(x.Id))
                .Select(x => new { x.Id, x.Username, x.Motto, x.Banned, x.DeletedAtUtc }).ToDictionaryAsync(x => x.Id);
            var openCounts = await db.PlayerReports.AsNoTracking().Where(x => x.ResolvedAtUtc == null).GroupBy(x => x.ReportedId)
                .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
            return Results.Ok(rows.Select(x => new
            {
                x.Id, x.Reason, x.Note, x.CreatedAtUtc, x.ResolvedAtUtc, x.ResolvedBy,
                reporter = people.GetValueOrDefault(x.ReporterId)?.Username ?? "?",
                reportedId = x.ReportedId,
                reported = people.GetValueOrDefault(x.ReportedId)?.Username ?? "?",
                reportedMotto = people.GetValueOrDefault(x.ReportedId)?.Motto ?? "",
                reportedBanned = people.GetValueOrDefault(x.ReportedId)?.Banned ?? false,
                openAgainst = openCounts.GetValueOrDefault(x.ReportedId)
            }));
        });

        admin.MapGet("/reports/count", async (RuneDbContext db) => Results.Ok(new { open = await db.PlayerReports.CountAsync(x => x.ResolvedAtUtc == null) }));

        // Closes one report, or with all=true every open report about the same player.
        admin.MapPost("/reports/{id:guid}/resolve", async (Guid id, bool? all, ClaimsPrincipal user, RuneDbContext db) =>
        {
            var report = await db.PlayerReports.FindAsync(id);
            if (report is null) return ApiError("not_found", "That report is gone.", 404);
            var who = user.FindFirstValue(ClaimTypes.Name) ?? "admin";
            var rows = all == true
                ? await db.PlayerReports.Where(x => x.ReportedId == report.ReportedId && x.ResolvedAtUtc == null).ToListAsync()
                : [report];
            foreach (var row in rows) { row.ResolvedAtUtc = DateTime.UtcNow; row.ResolvedBy = who.Length > 20 ? who[..20] : who; }
            await db.SaveChangesAsync();
            return Results.Ok(new { closed = rows.Count });
        });
    }
}
