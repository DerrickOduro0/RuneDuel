using RuneReign.Domain;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

// Draft mode: after both players enter the match, each bans one rune from the opponent's class rune die.
// Bans stay secret until both are in (or the clock runs out and the server picks for whoever is late),
// then turn 1 is rolled and the duel plays out under normal rules with the banned faces gone for good.
public static class Drafts
{
    public const int BanSeconds = 20;

    // Turns the match from "both accepted" into a duel: Draft opens the ban phase, every other mode rolls turn 1 now.
    public static void BeginDuel(CombatMatch match)
    {
        if (match.Mode == DuelMode.Draft && match.ShadeDifficulty is null)
        {
            match.BanDeadlineUtc = DateTime.UtcNow.AddSeconds(BanSeconds);
            // No dice and no turn timer until the bans are in, so turn 1 gets its full time.
            match.TurnStartedUtc = null;
            match.RuneA = null; match.FormA = null; match.RuneB = null; match.FormB = null;
            return;
        }
        RollTurnDice(match);
    }

    // The runes that can never land on this player's die this duel.
    public static IReadOnlyCollection<string> BannedFrom(CombatMatch match, bool isA) =>
        (isA ? match.BannedRuneA : match.BannedRuneB) is string rune ? [rune] : [];

    // Ends the ban phase when its time has run out, picking a random ban for whoever has not chosen.
    // Returns true while the ban phase is still running, so callers can refuse combat moves.
    public static bool Banning(CombatMatch match, ServerSettings server)
    {
        if (match.BanDeadlineUtc is not DateTime deadline) return false;
        // The same grace period as the accept step, so a click on the last second still lands.
        if (DateTime.UtcNow <= deadline.AddSeconds(server.AcceptGraceSeconds)) return true;
        match.BannedRuneA ??= RandomRune(match.ClassA);
        match.BannedRuneB ??= RandomRune(match.ClassB);
        FinishIfReady(match);
        return false;
    }

    // Records the rune this player removes from the opponent's die. Returns an error message, or null when it was taken.
    public static string? Ban(CombatMatch match, bool isA, string? rune)
    {
        var opponentClass = isA ? match.ClassB : match.ClassA;
        if (rune is null || !CombatEngine.GetRunes(opponentClass).Contains(rune)) return "Choose one of your opponent's runes.";
        if ((isA ? match.BannedRuneB : match.BannedRuneA) is not null) return "You have already chosen your ban.";
        if (isA) match.BannedRuneB = rune; else match.BannedRuneA = rune;
        FinishIfReady(match);
        return null;
    }

    private static void FinishIfReady(CombatMatch match)
    {
        if (match.BannedRuneA is null || match.BannedRuneB is null) return;
        match.BanDeadlineUtc = null;
        RollTurnDice(match);
    }

    private static string RandomRune(string className)
    {
        var runes = CombatEngine.GetRunes(className);
        return runes[Random.Shared.Next(runes.Count)];
    }

    // What the ban screen and the duel screen need. The opponent's ban on you stays hidden until the phase ends.
    public static object? Dto(CombatMatch match, bool isA, ServerSettings server)
    {
        if (match.Mode != DuelMode.Draft) return null;
        var banning = match.BanDeadlineUtc is not null;
        var opponentClass = isA ? match.ClassB : match.ClassA;
        var myBan = isA ? match.BannedRuneB : match.BannedRuneA;
        var theirBan = isA ? match.BannedRuneA : match.BannedRuneB;
        return new
        {
            phase = banning ? "ban" : "done",
            banSeconds = BanSeconds,
            secondsLeft = match.BanDeadlineUtc is DateTime deadline ? (int)Math.Ceiling(Math.Max(0, (deadline - DateTime.UtcNow).TotalSeconds)) : 0,
            opponentRunes = CombatEngine.GetRunes(opponentClass).Select(r => new { rune = r, symbol = CombatEngine.GetRuneSymbol(r) }),
            // The rune you removed from the opponent's die.
            myBan,
            myBanSymbol = myBan is null ? null : CombatEngine.GetRuneSymbol(myBan),
            // The rune the opponent removed from your die: null until both bans are in.
            bannedFromMe = banning ? null : theirBan,
            bannedFromMeSymbol = banning || theirBan is null ? null : CombatEngine.GetRuneSymbol(theirBan),
            opponentLocked = theirBan is not null
        };
    }
}
