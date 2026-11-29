using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

// Playing a duel: starting practice or the tutorial, reading the table, shaping dice, declaring, talismans, giving up, claiming a win, rematches.
public static class CombatEndpoints
{
    public static void MapCombatEndpoints(this WebApplication app)
    {
        // Practice against the Shade: a computer opponent. Nothing in the league, rating or quests changes.
        app.MapPost("/api/v1/shade/start", async (StartShadeRequest request, ClaimsPrincipal user, RuneDbContext db, GameRules rules, ServerSettings server) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null || player.ClassName is null) return ApiError("class_required", "Choose a class before you duel.", 400);
            var difficulty = (request.Difficulty ?? ShadeBot.Easy).ToLowerInvariant();
            if (!ShadeBot.IsDifficulty(difficulty)) return ApiError("invalid_difficulty", "Choose easy or hard.", 400);
            if (await ActiveMatch(db, player.Id, server) is not null)
                return ApiError("match_in_progress", "You still have a duel in progress. Continue it or forfeit it first.", 409);
            // Leave the ranked queue if the player was still searching.
            await db.MatchQueue.Where(x => x.PlayerId == player.Id && !x.Matched).ExecuteDeleteAsync();

            var classes = rules.Classes.Select(x => x.Name).ToList();
            var shadeClass = classes.Count > 0 ? classes[Random.Shared.Next(classes.Count)] : "Gravebound";
            var (_, gear) = await Equipment.Totals(db, player.Id);
            // The hard Shade wears modest gear; the easy one wears none.
            int[] shadeGear = difficulty == ShadeBot.Hard ? [1, 1, 0, 0, 1] : [0, 0, 0, 0, 0];
            var now = DateTime.UtcNow;
            var match = new CombatMatch
            {
                Id = Guid.NewGuid(),
                PlayerAId = player.Id,
                PlayerBId = ShadeOpponent.Id,
                ClassA = player.ClassName,
                ClassB = shadeClass,
                BonusesA = Equipment.Encode(gear),
                BonusesB = Equipment.Encode(shadeGear),
                ManaA = Math.Min(CombatEngine.ManaCap, CombatEngine.StartMana + gear[3]),
                ManaB = CombatEngine.StartMana,
                AcceptedA = true,
                AcceptedB = true,
                LastSeenA = now,
                LastSeenB = now,
                ShadeDifficulty = difficulty,
                LastLog = "The Shade rises from the mist. Read the dice, then declare your state."
            }.WithTalismans(difficulty == ShadeBot.Tutorial ? ShadeBot.TutorialTalisman : await EquippedTalisman(db, player.Id, "practice"), null);
            RollTurnDice(match);
            db.CombatMatches.Add(match);
            await db.SaveChangesAsync();
            return Results.Ok(new { matchId = match.Id });
        }).RequireAuthorization();

        // Finishing the guided first duel. The reward is paid once.
        app.MapPost("/api/v1/tutorial/complete", async (ClaimsPrincipal user, RuneDbContext db, GameRules r, ServerSettings server, CompleteTutorialRequest? request) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            var reward = 0;
            if (!player.TutorialDone)
            {
                player.TutorialDone = true;
                if (request?.Finished == true)
                {
                    reward = server.TutorialCoins;
                    player.Coins += reward;
                    Progression.Grant(player, Progression.Settings.XpTutorial);
                }
                await db.SaveChangesAsync();
            }
            return Results.Ok(new { reward, player = PlayerDto(player, r) });
        }).RequireAuthorization();

        app.MapGet("/api/v1/combat/active", async (ClaimsPrincipal user, RuneDbContext db, ServerSettings server) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            var match = await ActiveMatch(db, player.Id, server);
            if (match is null) return Results.Ok(new { active = false });
            var isA = match.PlayerAId == player.Id;
            var opponentName = await OpponentName(db, match, player.Id);
            return Results.Ok(new
            {
                active = true,
                matchId = match.Id,
                practice = match.ShadeDifficulty,
                mode = match.Mode,
                opponent = opponentName,
                opponentClass = isA ? match.ClassB : match.ClassA,
                myClass = isA ? match.ClassA : match.ClassB,
                turn = match.Turn,
                myHp = isA ? match.HpA : match.HpB,
                opponentHp = isA ? match.HpB : match.HpA,
                waitingForYou = (isA ? match.PendingA : match.PendingB) is null && (isA ? match.PendingB : match.PendingA) is not null
            });
        }).RequireAuthorization();

        app.MapGet("/api/v1/combat/{matchId:guid}", async (Guid matchId, ClaimsPrincipal user, RuneDbContext db, GameRules rules, ServerSettings server, GameEvents events) =>
        {
            var player = await CurrentPlayer(user, db);
            var match = await db.CombatMatches.FindAsync(matchId);
            if (player is null || match is null || (match.PlayerAId != player.Id && match.PlayerBId != player.Id))
                return ApiError("not_found", "Combat match not found.", 404);
            if (match.CompletedAtUtc is null)
            {
                Drafts.Banning(match, server);
                EnsureDice(match);
                MarkSeen(match, player.Id);
                var turn = match.Turn;
                await ApplyTurnTimer(db, match, rules, server);
                await db.SaveChangesAsync();
                // Reading the table can play a turn whose timer ran out; the opponent needs to hear about that.
                if (match.Turn != turn || match.CompletedAtUtc is not null) await events.Combat(match);
            }
            return Results.Ok(CombatDto(match, player.Id, player.Username, await OpponentName(db, match, player.Id), rules, server));
        }).RequireAuthorization().AddEndpointFilter(MatchLocks.Filter);

        app.MapPost("/api/v1/combat/{matchId:guid}/action", async (CombatActionRequest request, Guid matchId, ClaimsPrincipal user, RuneDbContext db, GameRules rules, ServerSettings server, GameEvents events) =>
        {
            var player = await CurrentPlayer(user, db);
            var match = await db.CombatMatches.FindAsync(matchId);
            if (player is null || match is null || (match.PlayerAId != player.Id && match.PlayerBId != player.Id))
                return ApiError("not_found", "Combat match not found.", 404);
            if (match.CompletedAtUtc is not null) return ApiError("match_complete", "This combat match is already complete.", 409);
            if (match.AcceptDeadlineUtc is not null) return ApiError("match_not_ready", "Both players must accept the match first.", 409);
            if (Drafts.Banning(match, server)) { await db.SaveChangesAsync(); return ApiError("ban_phase", "Choose your ban first. The dice roll once both bans are in.", 409); }
            if (!new[] { "Break", "Flow", "Bind" }.Contains(request.State)) return ApiError("invalid_state", "Choose Break, Flow, or Bind.", 400);
            MarkSeen(match, player.Id);
            EnsureDice(match);
            var isA = match.PlayerAId == player.Id;
            // Declaring a state locks you in. The dice were already rolled and shaped.
            if ((isA ? match.PendingA : match.PendingB) is not null) return ApiError("action_already_submitted", "Your state is already locked in.", 409);
            if (isA) match.PendingA = request.State; else match.PendingB = request.State;

            if (match.ShadeDifficulty is not null && match.PendingB is null)
                // The tutorial Shade follows a script so each round's lesson comes up.
                match.PendingB = match.ShadeDifficulty == ShadeBot.Tutorial
                    ? ShadeBot.DeclareTutorial(match.Turn, match.FormB!, match.FormA!, request.State, History(match.StatesA), Random.Shared)
                    : ShadeBot.Declare(match.ShadeDifficulty, match.FormB!, match.FormA!, History(match.StatesA), Random.Shared, History(match.StatesB));

            if (isA) match.MissedTurnsA = 0; else match.MissedTurnsB = 0;

            // A late answer still counts. If the turn has run out, the opponent who has not declared gets a random state.
            var forfeited = await ApplyTurnTimer(db, match, rules, server);
            if (!forfeited && !await ResolveRoundIfReady(db, match, rules, server))
                return ApiError("invalid_roll", "The server generated an invalid combat roll.", 500);
            await db.SaveChangesAsync();
            Push.YourTurn(match, player.Id, player.Username);
            await events.Combat(match);
            return Results.Ok(CombatDto(match, player.Id, player.Username, await OpponentName(db, match, player.Id), rules, server));
        }).RequireAuthorization().AddEndpointFilter(MatchLocks.Filter);

        // Shape your dice before declaring. Everything here is visible to the opponent.
        app.MapPost("/api/v1/combat/{matchId:guid}/shape", async (ShapeDiceRequest request, Guid matchId, ClaimsPrincipal user, RuneDbContext db, GameRules rules, ServerSettings server, GameEvents events) =>
        {
            var player = await CurrentPlayer(user, db);
            var match = await db.CombatMatches.FindAsync(matchId);
            if (player is null || match is null || (match.PlayerAId != player.Id && match.PlayerBId != player.Id))
                return ApiError("not_found", "Combat match not found.", 404);
            if (match.CompletedAtUtc is not null) return ApiError("match_complete", "This combat match is already complete.", 409);
            if (match.AcceptDeadlineUtc is not null) return ApiError("match_not_ready", "Both players must accept the match first.", 409);
            if (Drafts.Banning(match, server)) { await db.SaveChangesAsync(); return ApiError("ban_phase", "Choose your ban first. The dice roll once both bans are in.", 409); }
            MarkSeen(match, player.Id);
            EnsureDice(match);
            var isA = match.PlayerAId == player.Id;
            if ((isA ? match.PendingA : match.PendingB) is not null) return ApiError("already_locked", "You have already declared this turn.", 409);
            var className = isA ? match.ClassA : match.ClassB;
            var mana = isA ? match.ManaA : match.ManaB;
            var form = (isA ? match.FormA : match.FormB)!;
            if (Talismans.ShapingLocked(match.Talisman(isA)))
                return ApiError("talisman_locked", "Your Patient Stone holds your dice still this turn.", 409);
            if (IsFrozen(match, isA))
                return ApiError("frozen", "You are Frozen: your dice cannot be shaped this turn.", 409);

            switch (request.Kind)
            {
                case "reroll":
                {
                    if (isA ? match.PendingRerollA : match.PendingRerollB) return ApiError("already_rerolled", "You can reroll your rune once per turn.", 409);
                    var hp = isA ? match.HpA : match.HpB;
                    var (manaCost, hpCost) = RerollCost(match, isA);
                    // Flamecallers pay with blood instead of mana.
                    if (hpCost > 0)
                    {
                        if (hp <= hpCost) return ApiError("not_enough_hp", "You need more HP to reroll.", 400);
                        if (isA) match.HpA -= hpCost; else match.HpB -= hpCost;
                    }
                    if (manaCost > 0)
                    {
                        if (mana < manaCost) return ApiError("not_enough_mana", $"Rerolling your rune costs {manaCost} mana.", 400);
                        if (isA) match.ManaA -= manaCost; else match.ManaB -= manaCost;
                    }
                    // A free reroll from a talisman or Foresight is spent here, unless a Wild Runes trial already made it free.
                    var foresight = Effects(match, isA).Foresight;
                    if (foresight && !TrialSupport.FreeReroll(match) && !Talismans.RerollIsFree(match.Talisman(isA))) SpendForesight(match, isA);
                    else if (!TrialSupport.FreeReroll(match))
                    {
                        var (talismanAfter, _) = Talismans.SpendReroll(match.Talisman(isA));
                        match.SetTalisman(isA, talismanAfter);
                    }
                    // A reroll always lands on a different rune.
                    var current = (isA ? match.RuneA : match.RuneB)!;
                    var used = ParseRunes(isA ? match.UsedRunesA : match.UsedRunesB).Append(current).ToList();
                    var banned = Drafts.BannedFrom(match, isA);
                    var rune = CombatEngine.RollRune(className, used, Random.Shared, banned);
                    if (rune == current) rune = CombatEngine.RollRune(className, [current], Random.Shared, banned);
                    if (isA) { match.RuneA = rune; match.PendingRerollA = true; } else { match.RuneB = rune; match.PendingRerollB = true; }
                    break;
                }
                case "pick":
                {
                    if (request.Form is null || !CombatEngine.GetForms().Contains(request.Form)) return ApiError("invalid_form", "That form does not exist on the D8.", 400);
                    if ((isA ? match.PendingFormA : match.PendingFormB) is not null) return ApiError("already_picked", "You have already chosen your D8 this turn.", 409);
                    if (mana < CombatEngine.FormPickCost) return ApiError("not_enough_mana", $"Choosing a form costs {CombatEngine.FormPickCost} mana.", 400);
                    if (isA) { match.ManaA -= CombatEngine.FormPickCost; match.FormA = request.Form; match.PendingFormA = request.Form; }
                    else { match.ManaB -= CombatEngine.FormPickCost; match.FormB = request.Form; match.PendingFormB = request.Form; }
                    break;
                }
                case "shift":
                {
                    if (className != "Fateweaver") return ApiError("invalid_shift", "Only Fateweavers can shift the D8.", 400);
                    if (request.Direction is not (1 or -1)) return ApiError("invalid_shift", "Shift the D8 up (+1) or down (-1).", 400);
                    if ((isA ? match.PendingD8AdjustmentA : match.PendingD8AdjustmentB) != 0) return ApiError("already_shifted", "You can shift the D8 once per turn.", 409);
                    if ((isA ? match.PendingFormA : match.PendingFormB) is not null) return ApiError("already_picked", "You chose this D8 face, so it cannot be shifted.", 409);
                    var shifted = CombatEngine.ShiftForm(form, request.Direction);
                    if (shifted == form) return ApiError("invalid_shift", "The D8 cannot move further that way.", 400);
                    if (isA) { match.FormA = shifted; match.PendingD8AdjustmentA = request.Direction; } else { match.FormB = shifted; match.PendingD8AdjustmentB = request.Direction; }
                    break;
                }
                default:
                    return ApiError("invalid_shape", "Choose reroll, pick or shift.", 400);
            }
            await db.SaveChangesAsync();
            await events.Combat(match);
            return Results.Ok(CombatDto(match, player.Id, player.Username, await OpponentName(db, match, player.Id), rules, server));
        }).RequireAuthorization().AddEndpointFilter(MatchLocks.Filter);

        // Use an active talisman during shaping (Mirror Shard, Gambler's Coin, Patient Stone, Twin Mark).
        app.MapPost("/api/v1/combat/{matchId:guid}/talisman", async (Guid matchId, ClaimsPrincipal user, RuneDbContext db, GameRules rules, ServerSettings server, GameEvents events) =>
        {
            var player = await CurrentPlayer(user, db);
            var match = await db.CombatMatches.FindAsync(matchId);
            if (player is null || match is null || (match.PlayerAId != player.Id && match.PlayerBId != player.Id))
                return ApiError("not_found", "Combat match not found.", 404);
            if (match.CompletedAtUtc is not null) return ApiError("match_complete", "This combat match is already complete.", 409);
            if (match.AcceptDeadlineUtc is not null) return ApiError("match_not_ready", "Both players must accept the match first.", 409);
            if (Drafts.Banning(match, server)) { await db.SaveChangesAsync(); return ApiError("ban_phase", "Choose your ban first. The dice roll once both bans are in.", 409); }
            MarkSeen(match, player.Id);
            EnsureDice(match);
            var isA = match.PlayerAId == player.Id;
            if ((isA ? match.PendingA : match.PendingB) is not null) return ApiError("already_locked", "You have already declared this turn.", 409);
            var tal = match.Talisman(isA);
            if (!Talismans.IsActive(tal.Key)) return ApiError("no_talisman", "You have no talisman to use.", 400);
            if (Talismans.ChargesLeft(tal) <= 0) return ApiError("talisman_spent", "Your talisman has no charges left this duel.", 409);
            if (tal.Has(Talismans.FlagUsed)) return ApiError("talisman_used", "You can use your talisman once per turn.", 409);
            if (IsFrozen(match, isA)) return ApiError("frozen", "You are Frozen: you cannot use your talisman this turn.", 409);
            var manaCost = Talismans.UseManaCost(tal.Key);
            var hpCost = Talismans.UseHpCost(tal.Key);
            if ((isA ? match.ManaA : match.ManaB) < manaCost) return ApiError("not_enough_mana", $"Your talisman costs {manaCost} mana.", 400);
            if (hpCost > 0 && (isA ? match.HpA : match.HpB) <= hpCost) return ApiError("not_enough_hp", "You need more HP to use your talisman.", 400);
            if (isA) { match.ManaA -= manaCost; match.HpA -= hpCost; } else { match.ManaB -= manaCost; match.HpB -= hpCost; }
            var className = isA ? match.ClassA : match.ClassB;
            switch (Talismans.RuleOf(tal.Key))
            {
                case Talismans.MirrorShard:
                {
                    var flipped = Talismans.FlipForm((isA ? match.FormA : match.FormB)!);
                    if (isA) match.FormA = flipped; else match.FormB = flipped;
                    break;
                }
                case Talismans.GamblersCoin:
                {
                    var current = (isA ? match.RuneA : match.RuneB)!;
                    var rune = CombatEngine.RollRune(className, [current], Random.Shared, Drafts.BannedFrom(match, isA));
                    var form = CombatEngine.RollForm(Random.Shared);
                    if (isA) { match.RuneA = rune; match.FormA = form; match.PendingFormA = null; match.PendingD8AdjustmentA = 0; }
                    else { match.RuneB = rune; match.FormB = form; match.PendingFormB = null; match.PendingD8AdjustmentB = 0; }
                    break;
                }
                case Talismans.PatientStone:
                    if (isA) match.ManaA = Math.Min(CombatEngine.ManaCap, match.ManaA + 1); else match.ManaB = Math.Min(CombatEngine.ManaCap, match.ManaB + 1);
                    tal = tal.With(Talismans.FlagStill);
                    break;
                case Talismans.TwinMark:
                    tal = tal.With(Talismans.FlagTwin);
                    break;
            }
            match.SetTalisman(isA, tal.With(Talismans.FlagUsed) with { Uses = tal.Uses + 1 });
            await db.SaveChangesAsync();
            await events.Combat(match);
            return Results.Ok(CombatDto(match, player.Id, player.Username, await OpponentName(db, match, player.Id), rules, server));
        }).RequireAuthorization().AddEndpointFilter(MatchLocks.Filter);

        // Draft mode: ban one rune from the opponent's die before turn 1.
        app.MapPost("/api/v1/combat/{matchId:guid}/ban", async (BanRuneRequest request, Guid matchId, ClaimsPrincipal user, RuneDbContext db, GameRules rules, ServerSettings server, GameEvents events) =>
        {
            var player = await CurrentPlayer(user, db);
            var match = await db.CombatMatches.FindAsync(matchId);
            if (player is null || match is null || (match.PlayerAId != player.Id && match.PlayerBId != player.Id))
                return ApiError("not_found", "Combat match not found.", 404);
            if (match.CompletedAtUtc is not null) return ApiError("match_complete", "This combat match is already complete.", 409);
            MarkSeen(match, player.Id);
            if (!Drafts.Banning(match, server))
            {
                await db.SaveChangesAsync();
                return ApiError("no_ban_phase", "The ban phase is over.", 409);
            }
            if (Drafts.Ban(match, match.PlayerAId == player.Id, request.Rune) is string error)
                return ApiError("invalid_ban", error, 400);
            await db.SaveChangesAsync();
            // The opponent sees that a ban is in, or the reveal once both are.
            await events.Combat(match);
            return Results.Ok(CombatDto(match, player.Id, player.Username, await OpponentName(db, match, player.Id), rules, server));
        }).RequireAuthorization().AddEndpointFilter(MatchLocks.Filter);

        app.MapPost("/api/v1/combat/{matchId:guid}/give-up", async (Guid matchId, ClaimsPrincipal user, RuneDbContext db, GameRules rules, ServerSettings server, GameEvents events) =>
        {
            var player = await CurrentPlayer(user, db);
            var match = await db.CombatMatches.FindAsync(matchId);
            if (player is null || match is null || (match.PlayerAId != player.Id && match.PlayerBId != player.Id))
                return ApiError("not_found", "Combat match not found.", 404);
            if (match.CompletedAtUtc is not null)
                return ApiError("match_complete", "This combat match is already complete.", 409);

            await FinishByForfeit(db, match, player.Id, rules, server, $"{player.Username} forfeited the duel.");
            await events.Combat(match);
            return Results.Ok(CombatDto(match, player.Id, player.Username, await OpponentName(db, match, player.Id), rules, server));
        }).RequireAuthorization().AddEndpointFilter(MatchLocks.Filter);

        // When the opponent has left the duel for long enough, the player who stayed can take the win.
        app.MapPost("/api/v1/combat/{matchId:guid}/claim-win", async (Guid matchId, ClaimsPrincipal user, RuneDbContext db, GameRules rules, ServerSettings server, GameEvents events) =>
        {
            var player = await CurrentPlayer(user, db);
            var match = await db.CombatMatches.FindAsync(matchId);
            if (player is null || match is null || (match.PlayerAId != player.Id && match.PlayerBId != player.Id))
                return ApiError("not_found", "Combat match not found.", 404);
            if (match.CompletedAtUtc is not null)
                return ApiError("match_complete", "This combat match is already complete.", 409);
            var away = OpponentAwaySeconds(match, player.Id);
            if (away < server.AwayClaimSeconds)
                return ApiError("opponent_present", $"Your opponent is still in the duel. You can claim the win after {server.AwayClaimSeconds} seconds away.", 409);

            var opponentId = match.PlayerAId == player.Id ? match.PlayerBId : match.PlayerAId;
            var opponentName = await OpponentName(db, match, player.Id);
            MarkSeen(match, player.Id);
            await FinishByForfeit(db, match, opponentId, rules, server, $"{opponentName} left the duel and forfeited.");
            await events.Combat(match);
            return Results.Ok(CombatDto(match, player.Id, player.Username, opponentName, rules, server));
        }).RequireAuthorization().AddEndpointFilter(MatchLocks.Filter);

        // After a casual or friend duel either player can ask for another. When both have asked, a new duel starts.
        app.MapPost("/api/v1/combat/{matchId:guid}/rematch", async (Guid matchId, ClaimsPrincipal user, RuneDbContext db, GameRules rules, ServerSettings server, GameEvents events) =>
        {
            var player = await CurrentPlayer(user, db);
            var match = await db.CombatMatches.FindAsync(matchId);
            if (player is null || match is null || (match.PlayerAId != player.Id && match.PlayerBId != player.Id))
                return ApiError("not_found", "Combat match not found.", 404);
            var isA = match.PlayerAId == player.Id;
            var state = RematchDto(match, isA, server);
            if (match.RematchMatchId is null)
            {
                if (!state.Available)
                    return ApiError("no_rematch", match.Mode == DuelMode.Ranked ? "Ranked duels have no rematch. Find a new opponent." : "The rematch window has closed.", 409);
                if (isA) match.RematchA = true; else match.RematchB = true;
                if (match.RematchA && match.RematchB)
                {
                    var me = player;
                    var them = await db.Players.FindAsync(isA ? match.PlayerBId : match.PlayerAId);
                    if (them is null || them.ClassName is null || me.ClassName is null)
                        return ApiError("no_rematch", "Your opponent is no longer available.", 409);
                    if (await ActiveMatch(db, me.Id, server) is not null || await ActiveMatch(db, them.Id, server) is not null)
                        return ApiError("match_in_progress", "One of you is already in another duel.", 409);
                    // Swap sides so the other player is listed first.
                    var next = await StartDuelNow(db, them, me, match.Mode);
                    match.RematchMatchId = next.Id;
                }
                await db.SaveChangesAsync();
                // The other player sees the rematch request, or is taken into the new duel once both asked.
                await events.Combat(match);
            }
            return Results.Ok(CombatDto(match, player.Id, player.Username, await OpponentName(db, match, player.Id), rules, server));
        }).RequireAuthorization().AddEndpointFilter(MatchLocks.Filter);
    }
}
