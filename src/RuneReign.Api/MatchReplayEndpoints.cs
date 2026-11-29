using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

// Replays and post-match stats, built from the CombatRound rows saved as each round resolves.
// Everything is told from the viewer's side ("me" and "them"), so a client never has to know who was player A.
// The shapes are plain records so they stay stable for other clients (a Unity client may read them later).
public static class MatchReplayEndpoints
{
    public static readonly string[] States = ["Break", "Flow", "Bind"];

    public static void MapMatchReplayEndpoints(this WebApplication app)
    {
        // The whole duel, round by round, plus its stats. Only the two players can see it, as with /matches/{id}.
        app.MapGet("/api/v1/matches/{matchId:guid}/replay", async (Guid matchId, ClaimsPrincipal user, RuneDbContext db) =>
        {
            var (player, match) = await OwnFinishedMatch(user, db, matchId);
            if (player is null || match is null) return ApiError("not_found", "Match not found.", 404);
            var rounds = await db.CombatRounds.AsNoTracking().Where(x => x.MatchId == matchId).OrderBy(x => x.Turn).ToListAsync();
            var isA = match.PlayerAId == player.Id;
            var names = await db.Players.AsNoTracking().Where(x => x.Id == match.PlayerAId || x.Id == match.PlayerBId).ToDictionaryAsync(x => x.Id, x => x.Username);
            var myName = player.Username;
            var theirName = await OpponentName(db, match, player.Id);
            var start = StartingState(match);
            var replay = Replay(match, rounds, isA)
                .Select(r => r with { Log = NameLog(r.Log, isA ? myName : theirName, isA ? theirName : myName) }).ToList();
            return Results.Ok(new MatchReplay(
                HistoryEntry(match, player.Id, names),
                Side(myName, isA ? match.ClassA : match.ClassB, isA ? match.TalismanA : match.TalismanB),
                Side(theirName, isA ? match.ClassB : match.ClassA, isA ? match.TalismanB : match.TalismanA),
                CombatEngine.GetForms(),
                isA ? start.A : start.B,
                isA ? start.B : start.A,
                replay,
                // Rounds only cover clashes; a duel can also end by forfeit (timer, leaving) or an admin closing it as a draw.
                rounds.Count > 0 && (rounds[^1].HpA <= 0 || rounds[^1].HpB <= 0) ? "knockout" : match.IsDraw ? "closed" : "forfeit",
                NameLog(match.LastLog, isA ? myName : theirName, isA ? theirName : myName),
                Stats(replay)));
        }).RequireAuthorization();

        // Just the numbers for one duel.
        app.MapGet("/api/v1/matches/{matchId:guid}/stats", async (Guid matchId, ClaimsPrincipal user, RuneDbContext db) =>
        {
            var (player, match) = await OwnFinishedMatch(user, db, matchId);
            if (player is null || match is null) return ApiError("not_found", "Match not found.", 404);
            var rounds = await db.CombatRounds.AsNoTracking().Where(x => x.MatchId == matchId).OrderBy(x => x.Turn).ToListAsync();
            return Results.Ok(Stats(Replay(match, rounds, match.PlayerAId == player.Id)));
        }).RequireAuthorization();

        // The player's habits over their last N finished PvP duels. Practice against the Shade is left out,
        // because it would skew class matchups and says little about how they play people.
        app.MapGet("/api/v1/me/duel-stats", async (ClaimsPrincipal user, RuneDbContext db, int? last) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            var take = Math.Clamp(last ?? 20, 1, 100);
            var matches = await db.CombatMatches.AsNoTracking()
                .Where(x => (x.PlayerAId == player.Id || x.PlayerBId == player.Id) && x.CompletedAtUtc != null && x.ShadeDifficulty == null)
                .OrderByDescending(x => x.CompletedAtUtc)
                .Take(take)
                .ToListAsync();
            var ids = matches.Select(x => x.Id).ToList();
            var rounds = (await db.CombatRounds.AsNoTracking().Where(x => ids.Contains(x.MatchId)).ToListAsync())
                .GroupBy(x => x.MatchId).ToDictionary(g => g.Key, g => g.OrderBy(x => x.Turn).ToList());
            return Results.Ok(PlayerStats(player.Id, matches, rounds, take));
        }).RequireAuthorization();
    }

    // The die faces come along so a client can draw both dice without loading the game content first.
    private static ReplayPlayer Side(string name, string className, string? talisman) =>
        new(name, className, talisman, CombatEngine.GetRunes(className).Select(CombatEngine.GetRuneSymbol).ToList());

    private static async Task<(Player? Player, CombatMatch? Match)> OwnFinishedMatch(ClaimsPrincipal user, RuneDbContext db, Guid matchId)
    {
        var player = await CurrentPlayer(user, db);
        var match = await db.CombatMatches.AsNoTracking().FirstOrDefaultAsync(x => x.Id == matchId);
        if (player is null || match is null || (match.PlayerAId != player.Id && match.PlayerBId != player.Id) || match.CompletedAtUtc is null)
            return (player, null);
        return (player, match);
    }

    // Each side's HP, shield and mana before round one, worked out the same way NewDuel sets them:
    // start mana plus Focus from gear, then the talisman's starting cost (Iron Seal 28 HP, Ember Coal -1 mana).
    public static (ReplayResources A, ReplayResources B) StartingState(CombatMatch match)
    {
        var fresh = new CombatMatch
        {
            ManaA = Math.Min(CombatEngine.ManaCap, CombatEngine.StartMana + Equipment.Decode(match.BonusesA)[Equipment.Focus]),
            ManaB = Math.Min(CombatEngine.ManaCap, CombatEngine.StartMana + Equipment.Decode(match.BonusesB)[Equipment.Focus])
        }.WithTalismans(match.TalismanA, match.TalismanB);
        return (new ReplayResources(fresh.HpA, 0, fresh.ManaA), new ReplayResources(fresh.HpB, 0, fresh.ManaB));
    }

    // The saved rounds, turned to the viewer's side. Rounds saved before replays existed have no shield, mana or
    // damage; their damage falls back to the HP the side lost that round, and shield and mana stay null.
    public static List<ReplayRound> Replay(CombatMatch match, List<CombatRound> rounds, bool isA)
    {
        var start = StartingState(match);
        int prevA = start.A.Hp, prevB = start.B.Hp;
        var list = new List<ReplayRound>();
        foreach (var r in rounds)
        {
            var a = new ReplaySide(r.RuneA, CombatEngine.GetRuneSymbol(r.RuneA), r.FormA, CombatEngine.GetFormState(r.FormA), r.StateA,
                CombatEngine.GetFormState(r.FormA) == r.StateA, r.RerolledA, r.PickedFormA, r.ShiftA, r.TalismanFiredA,
                r.HpA, r.ShieldA, r.ManaA, r.DamageToA ?? Math.Max(0, prevA - r.HpA), SpellBook.Name(r.RuneA, r.FormA));
            var b = new ReplaySide(r.RuneB, CombatEngine.GetRuneSymbol(r.RuneB), r.FormB, CombatEngine.GetFormState(r.FormB), r.StateB,
                CombatEngine.GetFormState(r.FormB) == r.StateB, r.RerolledB, r.PickedFormB, r.ShiftB, r.TalismanFiredB,
                r.HpB, r.ShieldB, r.ManaB, r.DamageToB ?? Math.Max(0, prevB - r.HpB), SpellBook.Name(r.RuneB, r.FormB));
            var me = isA ? a : b;
            var them = isA ? b : a;
            list.Add(new ReplayRound(r.Turn, me, them, Clash(me.State, them.State), r.Log));
            prevA = r.HpA; prevB = r.HpB;
        }
        return list;
    }

    // "won" when my state beats theirs (Break > Flow > Bind > Break).
    public static string Clash(string mine, string theirs) =>
        mine == theirs ? "even" : ShadeBot.Counter(theirs) == mine ? "won" : "lost";

    public static MatchStats Stats(List<ReplayRound> rounds) =>
        new(rounds.Count, SideStats(rounds, mine: true), SideStats(rounds, mine: false));

    private static SideStats SideStats(List<ReplayRound> rounds, bool mine)
    {
        ReplaySide Own(ReplayRound r) => mine ? r.Me : r.Them;
        ReplaySide Other(ReplayRound r) => mine ? r.Them : r.Me;
        string ClashFor(ReplayRound r) => mine ? r.Clash : r.Clash switch { "won" => "lost", "lost" => "won", _ => "even" };
        // Damage dealt by this side is what the other side took.
        var biggest = rounds.Where(r => Other(r).DamageTaken > 0)
            .OrderByDescending(r => Other(r).DamageTaken).ThenBy(r => r.Turn)
            .Select(r => new BiggestHit(Other(r).DamageTaken, r.Turn, Own(r).Rune, Own(r).Form)).FirstOrDefault();
        return new SideStats(
            States.ToDictionary(s => s, s => rounds.Count(r => Own(r).State == s)),
            rounds.Count(r => ClashFor(r) == "won"),
            rounds.Count(r => ClashFor(r) == "lost"),
            rounds.Count(r => ClashFor(r) == "even"),
            rounds.Sum(r => Other(r).DamageTaken),
            rounds.Sum(r => Own(r).DamageTaken),
            biggest,
            rounds.Count(r => Own(r).Committed),
            rounds.Count(r => Own(r).Rerolled),
            rounds.Count(r => Own(r).PickedForm),
            rounds.Count(r => Own(r).TalismanFired is not null));
    }

    public static PlayerDuelStats PlayerStats(Guid playerId, List<CombatMatch> matches, Dictionary<Guid, List<CombatRound>> roundsByMatch, int last)
    {
        var states = States.ToDictionary(s => s, _ => 0);
        var matchups = new Dictionary<(string Mine, string Theirs), (int Duels, int Wins)>();
        int struckFirst = 0, struckFirstWins = 0, trailed = 0, trailedWins = 0, wins = 0, draws = 0;
        foreach (var m in matches)
        {
            var isA = m.PlayerAId == playerId;
            var won = !m.IsDraw && m.WinnerId == playerId;
            if (won) wins++;
            if (m.IsDraw) draws++;
            var key = (isA ? m.ClassA : m.ClassB, isA ? m.ClassB : m.ClassA);
            var mu = matchups.GetValueOrDefault(key);
            matchups[key] = (mu.Duels + 1, mu.Wins + (won ? 1 : 0));

            var rounds = roundsByMatch.GetValueOrDefault(m.Id) ?? [];
            foreach (var r in rounds)
            {
                var s = isA ? r.StateA : r.StateB;
                if (states.ContainsKey(s)) states[s]++;
            }
            // Who pulled ahead on HP first, and whether the player was ever behind at the end of a round.
            var hp = rounds.Select(r => isA ? (Mine: r.HpA, Theirs: r.HpB) : (Mine: r.HpB, Theirs: r.HpA)).ToList();
            var firstLead = hp.FirstOrDefault(x => x.Mine != x.Theirs);
            if (firstLead != default && firstLead.Mine > firstLead.Theirs) { struckFirst++; if (won) struckFirstWins++; }
            if (hp.Any(x => x.Mine < x.Theirs)) { trailed++; if (won) trailedWins++; }
        }
        var totalRounds = states.Values.Sum();
        var favorite = totalRounds == 0 ? null : states.OrderByDescending(x => x.Value).First().Key;
        return new PlayerDuelStats(
            last, matches.Count, wins, matches.Count - wins - draws, draws, Rate(wins, matches.Count),
            totalRounds,
            States.ToDictionary(s => s, s => new StateHabit(states[s], Rate(states[s], totalRounds))),
            favorite,
            favorite is null ? null : Rate(states[favorite], totalRounds),
            matchups.OrderByDescending(x => x.Value.Duels).ThenBy(x => x.Key.Mine).ThenBy(x => x.Key.Theirs)
                .Select(x => new MatchupRecord(x.Key.Mine, x.Key.Theirs, x.Value.Duels, x.Value.Wins, Rate(x.Value.Wins, x.Value.Duels))).ToList(),
            new WinRecord(struckFirst, struckFirstWins, Rate(struckFirstWins, struckFirst)),
            new WinRecord(trailed, trailedWins, Rate(trailedWins, trailed)));
    }

    // A share from 0 to 1, rounded to 3 places, or null when there is nothing to divide.
    private static double? Rate(int part, int whole) => whole == 0 ? null : Math.Round((double)part / whole, 3);
}

// runeFaces: the six rune symbols on this class's D6, in face order.
public sealed record ReplayPlayer(string Name, string ClassName, string? Talisman, List<string> RuneFaces);
public sealed record ReplayResources(int Hp, int? Shield, int? Mana);
// One side of a round. Hp, shield and mana are after the round; damageTaken is HP lost to the other side's spell, after shields.
public sealed record ReplaySide(
    string Rune, string Symbol, string Form, string FormState, string State, bool Committed,
    bool Rerolled, bool PickedForm, int Shift, string? TalismanFired,
    int Hp, int? Shield, int? Mana, int DamageTaken, string? Spell = null);
public sealed record ReplayRound(int Turn, ReplaySide Me, ReplaySide Them, string Clash, string Log);
public sealed record MatchReplay(
    object Match, ReplayPlayer Me, ReplayPlayer Them, IReadOnlyList<string> Forms, ReplayResources MyStart, ReplayResources TheirStart,
    List<ReplayRound> Rounds, string Ending, string FinalLog, MatchStats Stats);

public sealed record BiggestHit(int Damage, int Turn, string Rune, string Form);
public sealed record SideStats(
    Dictionary<string, int> States, int ClashesWon, int ClashesLost, int ClashesEven,
    int DamageDealt, int DamageTaken, BiggestHit? BiggestHit,
    int Committed, int Rerolls, int FormPicks, int TalismanFired);
public sealed record MatchStats(int Rounds, SideStats Me, SideStats Them);

public sealed record StateHabit(int Count, double? Share);
public sealed record MatchupRecord(string MyClass, string OpponentClass, int Duels, int Wins, double? WinRate);
public sealed record WinRecord(int Duels, int Wins, double? WinRate);
// struckFirst: duels where the player was the first to lead on HP. trailed: duels where they were behind on HP after some round.
public sealed record PlayerDuelStats(
    int Last, int Duels, int Wins, int Losses, int Draws, double? WinRate,
    int Rounds, Dictionary<string, StateHabit> States, string? FavoriteState, double? FavoriteShare,
    List<MatchupRecord> Matchups, WinRecord StruckFirst, WinRecord Trailed);
