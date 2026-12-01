using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;

namespace RuneReign.Api;

// Shared duel and player helpers used by the endpoint files: building duels, applying results, the turn timer,
// dice, matchmaking, and the shapes the API returns.
public static class Duels
{
    // A duel between two players with their gear fixed at this moment, so changing equipment mid-duel has no effect.
    public static async Task<CombatMatch> NewDuel(RuneDbContext db, Player a, Player b, string mode)
    {
        var (_, gearA) = await Equipment.Totals(db, a.Id);
        var (_, gearB) = await Equipment.Totals(db, b.Id);
        var match = new CombatMatch
        {
            Id = Guid.NewGuid(), PlayerAId = a.Id, PlayerBId = b.Id,
            ClassA = a.ClassName!, ClassB = b.ClassName!,
            BonusesA = Equipment.Encode(gearA), BonusesB = Equipment.Encode(gearB),
            ManaA = Math.Min(CombatEngine.ManaCap, CombatEngine.StartMana + gearA[3]),
            ManaB = Math.Min(CombatEngine.ManaCap, CombatEngine.StartMana + gearB[3]),
            Mode = mode
        }.WithTalismans(await EquippedTalisman(db, a.Id, mode), await EquippedTalisman(db, b.Id, mode));
        return mode == DuelMode.Trial ? match.WithTrial(TrialSupport.Current(DateTime.UtcNow)) : match;
    }

    // The talisman a player brings into a duel: enabled, and allowed in ranked when the duel is ranked.
    public static async Task<string?> EquippedTalisman(RuneDbContext db, Guid playerId, string mode)
    {
        var key = await db.PlayerTalismans.Where(x => x.PlayerId == playerId && x.Equipped).Select(x => x.TalismanKey).FirstOrDefaultAsync();
        if (key is null || !Talismans.IsKnown(key)) return null;
        var def = await db.Talismans.FindAsync(key);
        if (def is null || !def.Enabled || (mode == DuelMode.Ranked && !def.Ranked)) return null;
        return key;
    }

    // Friend duels and rematches: both players already agreed, so there is no Enter Match step.
    public static async Task<CombatMatch> StartDuelNow(RuneDbContext db, Player a, Player b, string mode)
    {
        var match = await NewDuel(db, a, b, mode);
        var now = DateTime.UtcNow;
        match.AcceptedA = true; match.AcceptedB = true;
        match.LastSeenA = now; match.LastSeenB = now; match.CreatedAtUtc = now;
        Drafts.BeginDuel(match);
        db.CombatMatches.Add(match);
        return match;
    }

    public static Task<FriendChallenge?> OpenChallenge(RuneDbContext db, Guid hostId)
    {
        var now = DateTime.UtcNow;
        return db.FriendChallenges.Where(x => x.HostId == hostId && x.CombatMatchId == null && x.ExpiresAtUtc > now)
            .OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync();
    }

    // Six characters without look-alikes (no 0/O, 1/I/L).
    public static string ChallengeCode()
    {
        const string alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        return new string(Enumerable.Range(0, 6).Select(_ => alphabet[Random.Shared.Next(alphabet.Length)]).ToArray());
    }

    public static object ChallengeDto(FriendChallenge c, string? invitee = null) => new
    {
        status = "open", matchId = (Guid?)null, code = c.Code,
        expiresInSeconds = (int)Math.Max(0, (c.ExpiresAtUtc - DateTime.UtcNow).TotalSeconds),
        invitee
    };

    public static RematchState RematchDto(CombatMatch match, bool isA, ServerSettings server)
    {
        var open = match.CompletedAtUtc is DateTime done && match.ShadeDifficulty is null && match.Mode != DuelMode.Ranked
            && (DateTime.UtcNow - done).TotalSeconds <= server.RematchSeconds;
        return new RematchState(
            open && match.RematchMatchId is null,
            isA ? match.RematchA : match.RematchB,
            isA ? match.RematchB : match.RematchA,
            match.RematchMatchId,
            match.CompletedAtUtc is DateTime end ? (int)Math.Max(0, server.RematchSeconds - (DateTime.UtcNow - end).TotalSeconds) : 0);
    }

    public static IResult ApiError(string code, string message, int status) => Results.Json(new { error = new { code, message } }, statusCode: status);

    public static async Task<Player?> CurrentPlayer(ClaimsPrincipal user, RuneDbContext db) =>
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && await db.Players.FindAsync(id) is { Banned: false } player ? player : null;

    public static object PlayerDto(Player p, GameRules r) => new
    {
        p.Username, p.Email, p.ClassName, p.League, leagueName = r.Leagues.FirstOrDefault(x => x.Number == p.League)?.Name ?? $"League {p.League}",
        p.Points, pointsPerLeague = r.PointsPerLeague, p.SeasonMatches, p.SeasonWins, p.Coins, p.Gems, p.TutorialDone, p.IsAdmin,
        progress = Progression.Progress(p.Xp), avatarUrl = ProfileEndpoints.AvatarUrl(p), p.Motto
    };

    // Records a finished duel once: league points for a win or loss, a match for both players, and new skill ratings.
    public static async Task ApplyResult(RuneDbContext db, CombatMatch match, Guid? winnerId, GameRules rules, ServerSettings server)
    {
        if (!match.ResultsApplied)
        {
            await ApplyProgress(db, match, winnerId);
            // A Tower floor: a first clear pays the floor's rewards. A duel left from the retired Gauntlet ends its run.
            if (match.Mode == DuelMode.Tower) await TowerEndpoints.Settle(db, match, winnerId);
            if (match.Mode == DuelMode.Gauntlet) await GauntletLegacy.Settle(db, match, winnerId);
        }
        // Practice duels against the Shade are never recorded.
        if (match.ShadeDifficulty is not null) match.ResultsApplied = true;
        // Casual and friend duels: no league points, rating or season matches. Casual pays a few coins; friend duels pay nothing,
        // so two accounts cannot farm each other.
        if (!match.ResultsApplied && match.Mode != DuelMode.Ranked)
        {
            if (DuelMode.PaysLikeCasual(match.Mode))
            {
                var playerA = await db.Players.FindAsync(match.PlayerAId);
                var playerB = await db.Players.FindAsync(match.PlayerBId);
                match.CoinsA = winnerId == match.PlayerAId ? server.CasualWinCoins : server.CasualLossCoins;
                match.CoinsB = winnerId == match.PlayerBId ? server.CasualWinCoins : server.CasualLossCoins;
                // Rune Trials pay like casual, plus a bonus for each of the first few trial wins of the week.
                if (match.Mode == DuelMode.Trial && winnerId is Guid trialWinner)
                {
                    var bonus = await TrialSupport.WinBonus(db, match, trialWinner);
                    if (trialWinner == match.PlayerAId) match.CoinsA += bonus; else match.CoinsB += bonus;
                }
                if (playerA is not null) playerA.Coins += match.CoinsA;
                if (playerB is not null) playerB.Coins += match.CoinsB;
            }
            match.ResultsApplied = true;
        }
        if (!match.ResultsApplied)
        {
            var playerA = await db.Players.FindAsync(match.PlayerAId);
            var playerB = await db.Players.FindAsync(match.PlayerBId);
            if (playerA is not null && playerB is not null)
            {
                var beforeA = (playerA.League, playerA.Points, playerA.SkillRating);
                var beforeB = (playerB.League, playerB.Points, playerB.SkillRating);
                if (winnerId is not null)
                {
                    var nextA = LeagueEngine.RecordResult(new LeagueState(playerA.League, playerA.Points, playerA.SeasonWins), winnerId == match.PlayerAId, rules);
                    var nextB = LeagueEngine.RecordResult(new LeagueState(playerB.League, playerB.Points, playerB.SeasonWins), winnerId == match.PlayerBId, rules);
                    playerA.League = nextA.League; playerA.Points = nextA.Points; playerA.SeasonWins = nextA.SeasonWins;
                    playerB.League = nextB.League; playerB.Points = nextB.Points; playerB.SeasonWins = nextB.SeasonWins;
                }
                playerA.SeasonMatches++;
                playerB.SeasonMatches++;
                var score = winnerId is null ? 0.5 : winnerId == match.PlayerAId ? 1.0 : 0.0;
                (playerA.SkillRating, playerB.SkillRating) = LeagueEngine.UpdateRatings(playerA.SkillRating, playerB.SkillRating, score);

                // Coins for playing ranked: more for a win, something for every finished duel.
                match.CoinsA = winnerId == match.PlayerAId ? server.WinCoins : server.LossCoins;
                match.CoinsB = winnerId == match.PlayerBId ? server.WinCoins : server.LossCoins;
                playerA.Coins += match.CoinsA;
                playerB.Coins += match.CoinsB;

                // Kept for the results screen and match history. A promotion counts as a full league of points.
                match.LeagueChangeA = beforeA.League - playerA.League;
                match.LeagueChangeB = beforeB.League - playerB.League;
                match.PointsDeltaA = match.LeagueChangeA * rules.PointsPerLeague + playerA.Points - beforeA.Points;
                match.PointsDeltaB = match.LeagueChangeB * rules.PointsPerLeague + playerB.Points - beforeB.Points;
                match.RatingDeltaA = playerA.SkillRating - beforeA.SkillRating;
                match.RatingDeltaB = playerB.SkillRating - beforeB.SkillRating;
                playerA.BestLeague = Math.Min(playerA.BestLeague, playerA.League);
                playerB.BestLeague = Math.Min(playerB.BestLeague, playerB.League);
                match.ResultsApplied = true;
            }
        }
        await db.MatchQueue.Where(x => x.CombatMatchId == match.Id).ExecuteDeleteAsync();
    }

    // XP and level-ups for both players, PvP win streaks, and the best league reached. Runs once per duel, before the result is marked applied.
    public static async Task ApplyProgress(RuneDbContext db, CombatMatch match, Guid? winnerId)
    {
        foreach (var isA in new[] { true, false })
        {
            var id = isA ? match.PlayerAId : match.PlayerBId;
            if (id == ShadeOpponent.Id) continue;
            var player = await db.Players.FindAsync(id);
            if (player is null) continue;
            var xp = Progression.DuelXp(match, id, winnerId);
            var levelBefore = Progression.LevelFor(player.Xp);
            var (newLevel, _, _) = Progression.Grant(player, xp);
            if (isA) { match.XpA = xp; match.LevelUpA = newLevel; } else { match.XpB = xp; match.LevelUpB = newLevel; }
            // Crafting materials from the duel, plus a Rune Tablet for each level gained.
            var drops = Materials.DuelDrops(match, id, winnerId, newLevel > 0 ? newLevel - levelBefore : 0);
            await Materials.Give(db, id, drops);
            if (isA) match.DropsA = Materials.Format(drops); else match.DropsB = Materials.Format(drops);
            // Class mastery for the class this player brought, from PvP only.
            if (Mastery.Counts(match))
            {
                var (masteryXp, masteryLevel) = await Mastery.Award(db, player, isA ? match.ClassA : match.ClassB, winnerId);
                if (isA) { match.MasteryXpA = masteryXp; match.MasteryLevelUpA = masteryLevel; } else { match.MasteryXpB = masteryXp; match.MasteryLevelUpB = masteryLevel; }
            }
            if (match.ShadeDifficulty is null && match.Mode != DuelMode.Friend && winnerId is not null)
            {
                if (winnerId == id) { player.WinStreak++; player.BestWinStreak = Math.Max(player.BestWinStreak, player.WinStreak); }
                else player.WinStreak = 0;
            }
        }
    }

    // A duel the player can continue: both players entered it and it has not finished.
    public static async Task<CombatMatch?> ActiveMatch(RuneDbContext db, Guid playerId, ServerSettings server)
    {
        await CloseDeadMatches(db, server);
        return await db.CombatMatches
            .Where(x => (x.PlayerAId == playerId || x.PlayerBId == playerId) && x.CompletedAtUtc == null && x.AcceptDeadlineUtc == null && x.AcceptedA && x.AcceptedB)
            .OrderByDescending(x => x.CreatedAtUtc)
            .FirstOrDefaultAsync();
    }

    // Removes unfinished duels that can never be played:
    // - ones from before the Enter Match step, which neither player accepted;
    // - ones that neither player has looked at for AbandonedMatchMinutes.
    // They are deleted with no league result, and their queue rows go with them so both players can search again.
    public static async Task CloseDeadMatches(RuneDbContext db, ServerSettings server)
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-server.AbandonedMatchMinutes);
        var dead = await db.CombatMatches
            .Where(x => x.CompletedAtUtc == null && x.AcceptDeadlineUtc == null &&
                (!(x.AcceptedA && x.AcceptedB) || ((x.LastSeenA ?? x.CreatedAtUtc) < cutoff && (x.LastSeenB ?? x.CreatedAtUtc) < cutoff)))
            .ToListAsync();
        if (dead.Count == 0) return;
        var ids = dead.Select(x => x.Id).ToList();
        await db.MatchQueue.Where(x => x.CombatMatchId != null && ids.Contains(x.CombatMatchId.Value)).ExecuteDeleteAsync();
        db.CombatMatches.RemoveRange(dead);
        await db.SaveChangesAsync();
    }

    // Rolls both players' dice for a new turn and clears last turn's shaping.
    // Resolves the round once both states are in. Returns false only if the server rolled dice that break the rules.
    public static async Task<bool> ResolveRoundIfReady(RuneDbContext db, CombatMatch match, GameRules rules, ServerSettings server)
    {
        if (match.PendingA is null || match.PendingB is null) return true;
        var a = new CombatAction(match.RuneA!, match.FormA!, match.PendingA, match.PendingD8AdjustmentA);
        var b = new CombatAction(match.RuneB!, match.FormB!, match.PendingB, match.PendingD8AdjustmentB);
        if (!CombatEngine.IsValidAction(match.ClassA, a) || !CombatEngine.IsValidAction(match.ClassB, b))
            return false;
        var talA = match.Talisman(true);
        var talB = match.Talisman(false);
        var result = CombatEngine.Resolve(match.ClassA, a, new CombatPlayerState(match.HpA, match.ShieldA, match.ManaA, MageEffects.Decode(match.EffectsA)),
            match.ClassB, b, new CombatPlayerState(match.HpB, match.ShieldB, match.ManaB, MageEffects.Decode(match.EffectsB)),
            Equipment.ToBonuses(Equipment.Decode(match.BonusesA)), Equipment.ToBonuses(Equipment.Decode(match.BonusesB)),
            Talismans.RoundEffects(talA), Talismans.RoundEffects(talB), TrialSupport.RoundEffects(match));
        if (match.ShadeDifficulty == ShadeBot.Tutorial) result = ShadeBot.TutorialGuard(match.Turn, result);
        match.HpA = result.PlayerA.Hp; match.ShieldA = result.PlayerA.Shield; match.ManaA = result.PlayerA.Mana;
        match.HpB = result.PlayerB.Hp; match.ShieldB = result.PlayerB.Shield; match.ManaB = result.PlayerB.Mana;
        match.EffectsA = result.PlayerA.Fx.Encode(); match.EffectsB = result.PlayerB.Fx.Encode();
        // Talismans that react to the round: Iron Seal, Ember Coal, Second Wind. Twin Mark counts as fired when it was active.
        var clashA = result.ClashWinner is null ? 0 : result.ClashWinner == 0 ? 1 : -1;
        var (nextTalA, manaA2, firedA) = Talismans.AfterRound(talA, clashA, result.BonusBlockedByA, match.HpA, match.ManaA);
        var (nextTalB, manaB2, firedB) = Talismans.AfterRound(talB, -clashA, result.BonusBlockedByB, match.HpB, match.ManaB);
        match.ManaA = manaA2; match.ManaB = manaB2;
        // Twin Mark only shows as fired when it actually earned the bonus (its side won the clash).
        match.TalismanFiredA = firedA || (talA.Has(Talismans.FlagTwin) && clashA > 0) ? talA.Key : null;
        match.TalismanFiredB = firedB || (talB.Has(Talismans.FlagTwin) && clashA < 0) ? talB.Key : null;
        match.SetTalisman(true, nextTalA);
        match.SetTalisman(false, nextTalB);
        match.UsedRunesA = AddUsedRune(match.UsedRunesA, a.Rune, Drafts.BannedFrom(match, true));
        match.UsedRunesB = AddUsedRune(match.UsedRunesB, b.Rune, Drafts.BannedFrom(match, false));
        match.LastRollA = JsonSerializer.Serialize(new { a.Rune, Symbol = CombatEngine.GetRuneSymbol(a.Rune), a.Form, Spell = SpellBook.Name(a.Rune, a.Form), a.State, a.D8Adjustment, Picked = match.PendingFormA is not null });
        match.LastRollB = JsonSerializer.Serialize(new { b.Rune, Symbol = CombatEngine.GetRuneSymbol(b.Rune), b.Form, Spell = SpellBook.Name(b.Rune, b.Form), b.State, b.D8Adjustment, Picked = match.PendingFormB is not null });
        db.CombatRounds.Add(new CombatRound
        {
            Id = Guid.NewGuid(), MatchId = match.Id, Turn = match.Turn,
            RuneA = a.Rune, FormA = a.Form, StateA = a.State,
            RuneB = b.Rune, FormB = b.Form, StateB = b.State,
            HpA = result.PlayerA.Hp, HpB = result.PlayerB.Hp, Log = result.Log,
            ShieldA = match.ShieldA, ShieldB = match.ShieldB, ManaA = match.ManaA, ManaB = match.ManaB,
            DamageToA = result.DamageToA, DamageToB = result.DamageToB,
            TalismanFiredA = match.TalismanFiredA, TalismanFiredB = match.TalismanFiredB,
            RerolledA = match.PendingRerollA, RerolledB = match.PendingRerollB,
            PickedFormA = match.PendingFormA is not null, PickedFormB = match.PendingFormB is not null,
            ShiftA = a.D8Adjustment, ShiftB = b.D8Adjustment,
            EffectsA = match.EffectsA, EffectsB = match.EffectsB
        });
        match.StatesA = AddHistory(match.StatesA, a.State);
        match.StatesB = AddHistory(match.StatesB, b.State);
        match.LastLog = result.Log; match.Turn++;
        match.PendingA = null; match.PendingB = null;
        if (result.Winner is not null || result.IsDraw)
        {
            match.WinnerId = result.Winner is null ? null : result.Winner == "A" ? match.PlayerAId : match.PlayerBId;
            match.IsDraw = result.IsDraw;
            match.CompletedAtUtc = DateTime.UtcNow;
            await ApplyResult(db, match, match.WinnerId, rules, server);
        }
        else
        {
            // The next turn's dice hit the table straight away.
            RollTurnDice(match);
        }
        return true;
    }

    // The turn timer for PvP duels. Once a turn has run past TurnSeconds, any player who has not declared gets a random
    // state and the round resolves. Letting the timer run out MissedTurnsForfeit turns in a row loses the duel.
    // Returns true when the duel ended by that forfeit. Practice duels against the Shade have no timer.
    public static async Task<bool> ApplyTurnTimer(RuneDbContext db, CombatMatch match, GameRules rules, ServerSettings server)
    {
        if (TurnSecondsLeft(match, server) is not 0) return false;
        var forfeitA = match.PendingA is null && match.MissedTurnsA + 1 >= Forfeits(server);
        var forfeitB = match.PendingB is null && match.MissedTurnsB + 1 >= Forfeits(server);
        // If both players have gone quiet, keep playing for them and let the abandoned-duel sweep close it.
        if (forfeitA != forfeitB)
        {
            var loserId = forfeitA ? match.PlayerAId : match.PlayerBId;
            var loserName = (await db.Players.FindAsync(loserId))?.Username ?? "Your opponent";
            await FinishByForfeit(db, match, loserId, rules, server, $"{loserName} let the timer run out {Forfeits(server)} turns in a row and forfeited.");
            return true;
        }
        string[] states = ["Break", "Flow", "Bind"];
        if (match.PendingA is null) { match.PendingA = states[Random.Shared.Next(3)]; match.MissedTurnsA++; }
        if (match.PendingB is null) { match.PendingB = states[Random.Shared.Next(3)]; match.MissedTurnsB++; }
        await ResolveRoundIfReady(db, match, rules, server);
        return false;
    }

    public static int Forfeits(ServerSettings server) => server.MissedTurnsForfeit <= 0 ? int.MaxValue : server.MissedTurnsForfeit;

    // Seconds left to declare this turn, or null when no timer runs (practice, timer off, duel not started or over).
    // The grace period covers slow connections, so a click on the last second still lands.
    public static int? TurnSecondsLeft(CombatMatch match, ServerSettings server)
    {
        if (server.TurnSeconds <= 0 || match.ShadeDifficulty is not null || match.CompletedAtUtc is not null || match.AcceptDeadlineUtc is not null || match.BanDeadlineUtc is not null || match.TurnStartedUtc is null)
            return null;
        var left = (match.TurnStartedUtc.Value.AddSeconds(server.TurnSeconds + server.AcceptGraceSeconds) - DateTime.UtcNow).TotalSeconds;
        return (int)Math.Max(0, Math.Ceiling(left));
    }

    public static void RollTurnDice(CombatMatch match)
    {
        match.TurnStartedUtc = DateTime.UtcNow;
        match.RuneA = CombatEngine.RollRune(match.ClassA, ParseRunes(match.UsedRunesA), Random.Shared, Drafts.BannedFrom(match, true));
        match.FormA = CombatEngine.RollForm(Random.Shared);
        match.RuneB = CombatEngine.RollRune(match.ClassB, ParseRunes(match.UsedRunesB), Random.Shared, Drafts.BannedFrom(match, false));
        match.FormB = CombatEngine.RollForm(Random.Shared);
        match.PendingRerollA = false; match.PendingRerollB = false;
        match.PendingD8AdjustmentA = 0; match.PendingD8AdjustmentB = 0;
        match.PendingFormA = null; match.PendingFormB = null;
        match.SetTalisman(true, Talismans.NewTurn(match.Talisman(true)));
        match.SetTalisman(false, Talismans.NewTurn(match.Talisman(false)));
        if (match.ShadeDifficulty is not null && !IsFrozen(match, false))
        {
            // The Shade shapes its dice in the open, before the player declares.
            var shaping = ShadeBot.Shape(match.ShadeDifficulty, match.FormB, match.ManaB, match.HpB, match.HpA, match.FormA, History(match.StatesA), History(match.StatesB));
            if (shaping.PickForm is not null)
            {
                match.FormB = shaping.PickForm;
                match.PendingFormB = shaping.PickForm;
                match.ManaB -= CombatEngine.FormPickCost;
            }
        }
    }

    // Duels that began before dice were rolled up front get their first roll here.
    public static void EnsureDice(CombatMatch match)
    {
        if (match.CompletedAtUtc is null && match.AcceptDeadlineUtc is null && match.BanDeadlineUtc is null && (match.RuneA is null || match.FormA is null || match.RuneB is null || match.FormB is null))
            RollTurnDice(match);
    }

    public static List<string> History(string? csv) => (csv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();

    public static string AddHistory(string? csv, string state) => string.Join(",", History(csv).Append(state).TakeLast(3));

    // The engine writes "A: ... B: ..." and "Mage A"; show the players' names instead.
    public static string NameLog(string log, string nameA, string nameB) =>
        (log.StartsWith("A: ") ? $"{nameA}: " + log[3..].Replace(". B: ", $". {nameB}: ") : log)
            .Replace("Mage A", nameA).Replace("Mage B", nameB);

    public static MageEffects Effects(CombatMatch match, bool isA) => MageEffects.Decode(isA ? match.EffectsA : match.EffectsB);

    // Freeze: no reroll, no D8 pick, no shift and no talisman this turn.
    public static bool IsFrozen(CombatMatch match, bool isA) => Effects(match, isA).Frozen > 0;

    // Perthro's Foresight makes the next reroll free; spent when the reroll is made.
    public static void SpendForesight(CombatMatch match, bool isA)
    {
        var fx = Effects(match, isA);
        if (!fx.Foresight) return;
        var encoded = (fx with { Foresight = false }).Encode();
        if (isA) match.EffectsA = encoded; else match.EffectsB = encoded;
    }

    // The effects on a mage's plate, with what each one does.
    public static object EffectsDto(CombatMatch match, bool isA) => Effects(match, isA).Visible().Select(x => new
    {
        key = x.Key, name = x.Name, value = x.Value,
        text = MageEffects.Glossary.FirstOrDefault(g => g.Key == x.Key).Text ?? ""
    }).ToList();

    // Insight from gear makes rerolls cheaper. Flamecallers pay HP instead of mana.
    public static (int Mana, int Hp) RerollCost(CombatMatch match, bool isA)
    {
        if (Talismans.RerollIsFree(match.Talisman(isA)) || TrialSupport.FreeReroll(match) || Effects(match, isA).Foresight) return (0, 0);
        var insight = Equipment.Decode(isA ? match.BonusesA : match.BonusesB)[Equipment.Insight];
        var flamecaller = (isA ? match.ClassA : match.ClassB) == "Flamecaller";
        return flamecaller ? (0, Math.Max(0, 1 - insight)) : (Math.Max(0, CombatEngine.RerollManaCost - insight), 0);
    }

    public static object DiceDto(string className, string? rune, string? form, bool rerolled, string? picked, int shift) => new
    {
        rune,
        symbol = rune is null ? null : CombatEngine.GetRuneSymbol(rune),
        form,
        formState = form is null ? null : CombatEngine.GetFormState(form),
        spell = rune is null || form is null ? null : SpellBook.Name(rune, form),
        spellText = rune is null || form is null ? null : SpellBook.Describe(rune, form),
        rerolled,
        picked = picked is not null,
        shifted = shift != 0
    };

    public static object HistoryEntry(CombatMatch x, Guid playerId, Dictionary<Guid, string> names)
    {
        var isA = x.PlayerAId == playerId;
        var opponentId = isA ? x.PlayerBId : x.PlayerAId;
        return new
        {
            matchId = x.Id,
            completedAtUtc = x.CompletedAtUtc,
            practice = x.ShadeDifficulty,
            mode = x.Mode,
            opponent = x.ShadeDifficulty is not null ? "The Shade" : names.GetValueOrDefault(opponentId, "Opponent"),
            myClass = isA ? x.ClassA : x.ClassB,
            opponentClass = isA ? x.ClassB : x.ClassA,
            result = x.IsDraw ? "draw" : x.WinnerId == playerId ? "win" : "loss",
            turns = Math.Max(1, x.Turn - 1),
            pointsDelta = isA ? x.PointsDeltaA : x.PointsDeltaB,
            leagueChange = isA ? x.LeagueChangeA : x.LeagueChangeB,
            ratingDelta = isA ? x.RatingDeltaA : x.RatingDeltaB,
            coins = isA ? x.CoinsA : x.CoinsB,
            xp = isA ? x.XpA : x.XpB,
            log = x.LastLog
        };
    }

    public static async Task<string> OpponentName(RuneDbContext db, CombatMatch match, Guid playerId)
    {
        if (match.Mode == DuelMode.Tower) return await TowerEndpoints.OpponentName(db, match);
        if (match.Mode == DuelMode.Gauntlet) return await GauntletLegacy.OpponentName(db, match);
        if (match.ShadeDifficulty is not null) return match.ShadeDifficulty switch
        {
            ShadeBot.Hard => "The Shade (Hard)",
            ShadeBot.Tutorial => "The Shade (Training)",
            _ => "The Shade (Easy)"
        };
        var opponent = await db.Players.FindAsync(match.PlayerAId == playerId ? match.PlayerBId : match.PlayerAId);
        return opponent?.Username ?? "Opponent";
    }

    public static void MarkSeen(CombatMatch match, Guid playerId)
    {
        // The Shade never leaves, so a practice duel only goes stale if the player does.
        if (match.ShadeDifficulty is not null) { match.LastSeenA = DateTime.UtcNow; match.LastSeenB = DateTime.UtcNow; return; }
        if (match.PlayerAId == playerId) match.LastSeenA = DateTime.UtcNow; else match.LastSeenB = DateTime.UtcNow;
    }

    public static int OpponentAwaySeconds(CombatMatch match, Guid playerId)
    {
        if (match.ShadeDifficulty is not null) return 0;
        var seen = match.PlayerAId == playerId ? match.LastSeenB : match.LastSeenA;
        var since = seen ?? match.CreatedAtUtc;
        return (int)Math.Max(0, (DateTime.UtcNow - since).TotalSeconds);
    }

    public static async Task FinishByForfeit(RuneDbContext db, CombatMatch match, Guid loserId, GameRules rules, ServerSettings server, string log)
    {
        var winnerId = match.PlayerAId == loserId ? match.PlayerBId : match.PlayerAId;
        match.WinnerId = winnerId;
        match.LastLog = log;
        match.CompletedAtUtc = DateTime.UtcNow;
        match.PendingA = null;
        match.PendingB = null;
        await ApplyResult(db, match, winnerId, rules, server);
        await db.SaveChangesAsync();
    }

    // Cancels found matches whose Enter Match window ran out. Returns the players involved, so they can be told.
    public static async Task<List<Guid>> ResolveExpiredPendingMatches(RuneDbContext db, ServerSettings server)
    {
        var cutoff = DateTime.UtcNow.AddSeconds(-server.AcceptGraceSeconds);
        var expired = await db.CombatMatches
            .Where(x => x.AcceptDeadlineUtc != null && x.AcceptDeadlineUtc < cutoff && x.CompletedAtUtc == null)
            .ToListAsync();
        if (expired.Count == 0) return [];
        foreach (var match in expired)
        {
            var anyoneAccepted = match.AcceptedA || match.AcceptedB;
            var entries = await db.MatchQueue.Where(x => x.CombatMatchId == match.Id).ToListAsync();
            foreach (var entry in entries)
            {
                var accepted = entry.PlayerId == match.PlayerAId ? match.AcceptedA : match.AcceptedB;
                // Players who pressed Enter Match (or everyone, if nobody did) go back to searching; the one who missed it leaves the queue.
                if (accepted || !anyoneAccepted)
                {
                    entry.Matched = false; entry.OpponentId = null; entry.CombatMatchId = null;
                    entry.LastHeartbeatUtc = DateTime.UtcNow;
                }
                else db.MatchQueue.Remove(entry);
            }
            db.CombatMatches.Remove(match);
        }
        await db.SaveChangesAsync();
        return expired.SelectMany(x => new[] { x.PlayerAId, x.PlayerBId }).ToList();
    }

    public static async Task RemoveCompletedMatchQueueEntries(RuneDbContext db)
    {
        var matchedEntries = await db.MatchQueue.Where(x => x.Matched && x.CombatMatchId != null).ToListAsync();
        if (matchedEntries.Count == 0) return;

        var combatIds = matchedEntries.Select(x => x.CombatMatchId!.Value).Distinct().ToList();
        var completedCombatIds = await db.CombatMatches
            .Where(x => combatIds.Contains(x.Id) && x.CompletedAtUtc != null)
            .Select(x => x.Id)
            .ToListAsync();
        if (completedCombatIds.Count > 0)
            await db.MatchQueue.Where(x => x.CombatMatchId != null && completedCombatIds.Contains(x.CombatMatchId.Value)).ExecuteDeleteAsync();
    }

    public static async Task RemoveExpiredQueueEntries(RuneDbContext db, GameRules rules)
    {
        await RemoveCompletedMatchQueueEntries(db);
        var cutoff = DateTime.UtcNow.AddSeconds(-rules.QueueTimeoutSeconds);
        var expiredCombatIds = await db.MatchQueue
            .Where(x => x.Matched && x.CombatMatchId != null && (x.LastHeartbeatUtc ?? x.JoinedAtUtc) < cutoff)
            .Select(x => x.CombatMatchId!.Value)
            .Distinct()
            .ToListAsync();
        if (expiredCombatIds.Count > 0)
            await db.MatchQueue.Where(x => x.CombatMatchId != null && expiredCombatIds.Contains(x.CombatMatchId.Value)).ExecuteDeleteAsync();

        await db.MatchQueue
            .Where(x => !x.Matched && (x.LastHeartbeatUtc ?? x.JoinedAtUtc) < cutoff)
            .ExecuteDeleteAsync();
    }

    public static object CombatDto(CombatMatch match, Guid playerId, string playerName, string opponentName, GameRules rules, ServerSettings server)
    {
        var isA = match.PlayerAId == playerId;
        var awaySeconds = match.CompletedAtUtc is null ? OpponentAwaySeconds(match, playerId) : 0;
        var myClass = isA ? match.ClassA : match.ClassB;
        var opponentClass = isA ? match.ClassB : match.ClassA;
        return new
        {
            matchId = match.Id, turn = match.Turn, playerName, opponent = opponentName,
            myClass, myCoreRule = rules.Classes.FirstOrDefault(x => x.Name == myClass)?.CoreRule,
            opponentClass, opponentCoreRule = rules.Classes.FirstOrDefault(x => x.Name == opponentClass)?.CoreRule,
            status = match.CompletedAtUtc is null ? "active" : "finished",
            myHp = isA ? match.HpA : match.HpB, myShield = isA ? match.ShieldA : match.ShieldB, myMana = isA ? match.ManaA : match.ManaB,
            opponentHp = isA ? match.HpB : match.HpA, opponentShield = isA ? match.ShieldB : match.ShieldA, opponentMana = isA ? match.ManaB : match.ManaA,
            waitingForOpponent = isA ? match.PendingA is not null : match.PendingB is not null,
            winner = match.WinnerId is null ? null : match.WinnerId == playerId ? "me" : "opponent",
            draw = match.IsDraw,
            completedAtUtc = match.CompletedAtUtc,
            log = NameLog(match.LastLog, isA ? playerName : opponentName, isA ? opponentName : playerName), lastRoll = JsonSerializer.Deserialize<object>(isA ? match.LastRollA ?? "null" : match.LastRollB ?? "null"),
            opponentRoll = JsonSerializer.Deserialize<object>(isA ? match.LastRollB ?? "null" : match.LastRollA ?? "null"),
            usedRunes = ParseRunes(isA ? match.UsedRunesA : match.UsedRunesB).ToArray(),
            states = new[] { "Break", "Flow", "Bind" },
            forms = CombatEngine.GetForms(),
            formPickCost = CombatEngine.FormPickCost,
            manaCap = CombatEngine.ManaCap,
            myGear = Equipment.StatsObject(Equipment.Decode(isA ? match.BonusesA : match.BonusesB)),
            opponentGear = Equipment.StatsObject(Equipment.Decode(isA ? match.BonusesB : match.BonusesA)),
            practice = match.ShadeDifficulty,
            mode = match.Mode,
            trial = WeeklyTrials.Find(match.TrialKey) is { } trialRule ? TrialSupport.Dto(trialRule, DateTime.UtcNow) : null,
            rematch = RematchDto(match, isA, server),
            myDice = DiceDto(myClass, isA ? match.RuneA : match.RuneB, isA ? match.FormA : match.FormB, isA ? match.PendingRerollA : match.PendingRerollB, isA ? match.PendingFormA : match.PendingFormB, isA ? match.PendingD8AdjustmentA : match.PendingD8AdjustmentB),
            opponentDice = DiceDto(opponentClass, isA ? match.RuneB : match.RuneA, isA ? match.FormB : match.FormA, isA ? match.PendingRerollB : match.PendingRerollA, isA ? match.PendingFormB : match.PendingFormA, isA ? match.PendingD8AdjustmentB : match.PendingD8AdjustmentA),
            opponentLocked = (isA ? match.PendingB : match.PendingA) is not null,
            myHistory = History(isA ? match.StatesA : match.StatesB),
            opponentHistory = History(isA ? match.StatesB : match.StatesA),
            myEffects = EffectsDto(match, isA),
            opponentEffects = EffectsDto(match, !isA),
            myFrozen = IsFrozen(match, isA),
            myTalisman = TalismanCatalog.Dto(match.Talisman(isA), isA ? match.TalismanFiredA : match.TalismanFiredB),
            opponentTalisman = TalismanCatalog.Dto(match.Talisman(!isA), isA ? match.TalismanFiredB : match.TalismanFiredA),
            rerollManaCost = RerollCost(match, isA).Mana,
            rerollHpCost = RerollCost(match, isA).Hp,
            result = match.CompletedAtUtc is null ? null : new
            {
                pointsDelta = isA ? match.PointsDeltaA : match.PointsDeltaB,
                leagueChange = isA ? match.LeagueChangeA : match.LeagueChangeB,
                ratingDelta = isA ? match.RatingDeltaA : match.RatingDeltaB,
                coins = isA ? match.CoinsA : match.CoinsB,
                xp = isA ? match.XpA : match.XpB,
                drops = Materials.DescribeCached(Materials.Parse(isA ? match.DropsA : match.DropsB)),
                levelUp = LevelUpDto(isA ? match.LevelUpA : match.LevelUpB, isA ? match.XpA : match.XpB),
                masteryXp = isA ? match.MasteryXpA : match.MasteryXpB,
                masteryLevelUp = (isA ? match.MasteryLevelUpA : match.MasteryLevelUpB) is > 0 and var ml ? Mastery.LevelReward(myClass, ml) : null,
                turns = Math.Max(1, match.Turn - 1)
            },
            opponentAway = match.CompletedAtUtc is null && awaySeconds >= server.AwayNoticeSeconds,
            opponentAwaySeconds = awaySeconds,
            claimWinInSeconds = Math.Max(0, server.AwayClaimSeconds - awaySeconds),
            turnSeconds = server.TurnSeconds,
            // Shown without the grace period, so a click on the last second shown still lands.
            turnSecondsLeft = TurnSecondsLeft(match, server) is int left ? Math.Max(0, left - server.AcceptGraceSeconds) : (int?)null,
            myMissedTurns = isA ? match.MissedTurnsA : match.MissedTurnsB,
            missedTurnsForfeit = server.MissedTurnsForfeit,
            draft = Drafts.Dto(match, isA, server)
        };
    }

    // What a level-up paid. Rebuilt from the level reached, so it matches whatever the settings were then as long as they are unchanged.
    public static object? LevelUpDto(int newLevel, int xp)
    {
        if (newLevel <= 0) return null;
        var s = Progression.Settings;
        return new { level = newLevel, coins = s.LevelUpCoins, gems = newLevel % s.GemLevelEvery == 0 ? s.LevelUpGems : 0 };
    }

    public static IReadOnlyCollection<string> ParseRunes(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return [];
        return value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    // Once every face that can still roll has been used, the die starts fresh. Banned faces (Draft) count as spent,
    // so with one ban the die resets after five runes instead of running out of faces.
    public static string AddUsedRune(string value, string rune, IReadOnlyCollection<string>? banned = null)
    {
        var used = ParseRunes(value).ToHashSet(StringComparer.Ordinal);
        used.Add(rune);
        var spent = used.Union(banned ?? []).Count();
        return spent >= 6 ? "" : string.Join(",", used);
    }

    // Pairs two searching players if it can. Returns the new (not yet accepted) duel, or null when nobody was paired.
    public static async Task<CombatMatch?> TryMatch(RuneDbContext db, GameRules rules, ServerSettings server)
    {
        var cutoff = DateTime.UtcNow.AddSeconds(-rules.QueueTimeoutSeconds);
        var waiting = await db.MatchQueue
            .Where(x => !x.Matched && (x.LastHeartbeatUtc ?? x.JoinedAtUtc) >= cutoff)
            .OrderBy(x => x.JoinedAtUtc)
            .ToListAsync();
        foreach (var first in waiting)
        {
            var p1 = await db.Players.FindAsync(first.PlayerId);
            if (p1 is null) continue;
            var candidates = new List<(MatchQueueEntry Entry, Player Player, int RatingGap)>();
            foreach (var candidateEntry in waiting.Where(x => x.Id != first.Id && x.Mode == first.Mode))
            {
                var candidate = await db.Players.FindAsync(candidateEntry.PlayerId);
                if (candidate is null || candidate.ClassName is null) continue;

                var firstProtected = p1.SeasonMatches < rules.ProtectedBracketMatches;
                var candidateProtected = candidate.SeasonMatches < rules.ProtectedBracketMatches;
                var oldestWait = Math.Max(
                    (DateTime.UtcNow - first.JoinedAtUtc).TotalSeconds,
                    (DateTime.UtcNow - candidateEntry.JoinedAtUtc).TotalSeconds);
                var protectedBracketAllowed = first.Mode != DuelMode.Ranked || firstProtected == candidateProtected
                    || (!firstProtected && !candidateProtected)
                    || oldestWait >= rules.ProtectedBracketMaxWaitSeconds;
                if (!protectedBracketAllowed) continue;

                var waitSeconds = (int)Math.Max(0, oldestWait);
                var gap = Math.Min(
                    rules.MaximumMatchmakingGap,
                    rules.InitialMatchmakingGap + waitSeconds / rules.MatchmakingGapExpansionSeconds * rules.InitialMatchmakingGap);
                var ratingGap = Math.Abs(p1.SkillRating - candidate.SkillRating);
                if (ratingGap <= gap)
                    candidates.Add((candidateEntry, candidate, ratingGap));
            }

            var best = candidates
                .OrderBy(x => x.RatingGap)
                .ThenBy(x => x.Entry.JoinedAtUtc)
                .FirstOrDefault();
            if (best.Player is not null)
            {
                first.Matched = true; first.OpponentId = best.Player.Id;
                best.Entry.Matched = true; best.Entry.OpponentId = p1.Id;
                var combat = await NewDuel(db, p1, best.Player, first.Mode);
                combat.AcceptDeadlineUtc = DateTime.UtcNow.AddSeconds(server.AcceptWindowSeconds);
                db.CombatMatches.Add(combat);
                first.CombatMatchId = combat.Id;
                best.Entry.CombatMatchId = combat.Id;
                await db.SaveChangesAsync();
                Push.MatchFound(combat);
                return combat;
            }
        }
        return null;
    }
}
