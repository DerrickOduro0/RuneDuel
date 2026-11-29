namespace RuneReign.Domain;

public sealed record CombatAction(string Rune, string Form, string State, int D8Adjustment = 0);
public sealed record RuneValues(int Damage, int Shield, int Heal, int SelfDamage);
public sealed record CombatRoll(string Rune, string Form, string State);
// Effects: Burn, Chill, Mark and the rest, carried from round to round. Null means none.
public sealed record CombatPlayerState(int Hp = 30, int Shield = 0, int Mana = 0, MageEffects? Effects = null)
{
    public MageEffects Fx => Effects ?? MageEffects.None;
}
// Equipment bonuses, already capped by the server. Focus only changes starting mana, so it is not here.
// Edge: +damage when you win the clash. Pierce: ignores that much enemy shield. Resolve: -damage taken when you lose the clash.
public sealed record CombatBonuses(int Power = 0, int Guard = 0, int Vigor = 0, int Grit = 0, int Edge = 0, int Pierce = 0, int Resolve = 0)
{
    public static readonly CombatBonuses None = new();
}
public sealed record CombatResult(
    CombatPlayerState PlayerA,
    CombatPlayerState PlayerB,
    string Log,
    string? Winner,
    string? Loser,
    bool IsDraw)
{
    // Which side won the clash (0 = A, 1 = B), or null when both declared the same state.
    public int? ClashWinner { get; init; }
    // True when that side's Iron Seal cancelled the winner's +2 this round.
    public bool BonusBlockedByA { get; init; }
    public bool BonusBlockedByB { get; init; }
    // HP each side lost to the other's spell this round, after shields (not counting recoil). Kept for replays and stats.
    public int DamageToA { get; init; }
    public int DamageToB { get; init; }
}

public static class CombatEngine
{
    public const int StartMana = 1;
    public const int ManaCap = 5;
    public const int FormPickCost = 2;
    public const int MaxDamage = 12;
    public const int MaxShield = 8;
    private static readonly string[] Forms = ["Bolt", "Wave", "Ward", "Drain", "Curse", "Surge", "Echo", "Nova"];
    private static readonly Dictionary<string, string> FormTypes = new()
    {
        ["Bolt"] = "Break", ["Nova"] = "Break", ["Wave"] = "Flow", ["Surge"] = "Flow",
        ["Echo"] = "Flow", ["Ward"] = "Bind", ["Drain"] = "Bind", ["Curse"] = "Bind"
    };
    private static readonly Dictionary<string, string> Beats = new() { ["Break"] = "Flow", ["Flow"] = "Bind", ["Bind"] = "Break" };
    private static readonly Dictionary<string, string[]> Runes = new()
    {
        ["Flamecaller"] = ["Kenaz", "Sowilo", "Nauthiz", "Thurisaz", "Hagalaz", "Dagaz"],
        ["Frostwarden"] = ["Isa", "Algiz", "Uruz", "Othala", "Berkano", "Laguz"],
        ["Fateweaver"] = ["Perthro", "Ansuz", "Tiwaz", "Mannaz", "Gebo", "Fehu"],
        ["Gravebound"] = ["Eihwaz", "Jera", "Ingwaz", "Raidho", "Ehwaz", "Wunjo"]
    };
    private static readonly Dictionary<string, string> RuneSymbols = new()
    {
        ["Fehu"] = "ᚠ", ["Uruz"] = "ᚢ", ["Thurisaz"] = "ᚦ", ["Ansuz"] = "ᚨ",
        ["Raidho"] = "ᚱ", ["Kenaz"] = "ᚲ", ["Gebo"] = "ᚷ", ["Wunjo"] = "ᚹ",
        ["Hagalaz"] = "ᚺ", ["Nauthiz"] = "ᚾ", ["Isa"] = "ᛁ", ["Jera"] = "ᛃ",
        ["Eihwaz"] = "ᛇ", ["Perthro"] = "ᛈ", ["Algiz"] = "ᛉ", ["Sowilo"] = "ᛊ",
        ["Tiwaz"] = "ᛏ", ["Berkano"] = "ᛒ", ["Ehwaz"] = "ᛖ", ["Mannaz"] = "ᛗ",
        ["Laguz"] = "ᛚ", ["Ingwaz"] = "ᛜ", ["Dagaz"] = "ᛞ", ["Othala"] = "ᛟ"
    };

    public static IReadOnlyList<string> GetRunes(string className) => Runes.TryGetValue(className, out var runes) ? runes : [];
    public static IReadOnlyList<string> GetForms() => Forms;
    public static IReadOnlyList<string> GetClasses() => Runes.Keys.ToList();
    public static string GetFormState(string form) => FormTypes.TryGetValue(form, out var state) ? state : "Break";
    public static string GetRuneSymbol(string rune) => RuneSymbols.TryGetValue(rune, out var symbol) ? symbol : "ᛟ";
    public static CombatAction Roll(string className, string state, IReadOnlyCollection<string>? excludedRunes = null, int d8Adjustment = 0, string? chosenForm = null)
    {
        var excluded = excludedRunes ?? [];
        var runes = GetRunes(className).Where(rune => !excluded.Contains(rune)).ToArray();
        if (runes.Length == 0) runes = GetRunes(className).ToArray();
        var formIndex = Random.Shared.Next(Forms.Length);
        // Spending mana lets the player pick the D8 face, so only the rune die is rolled.
        var picked = chosenForm is not null ? Array.IndexOf(Forms, chosenForm) : -1;
        if (picked >= 0)
            return new CombatAction(runes[Random.Shared.Next(runes.Length)], Forms[picked], state, 0);
        if (className == "Fateweaver")
            formIndex = Math.Clamp(formIndex + Math.Clamp(d8Adjustment, -1, 1), 0, Forms.Length - 1);
        return new CombatAction(runes[Random.Shared.Next(runes.Length)], Forms[formIndex], state, className == "Fateweaver" ? Math.Clamp(d8Adjustment, -1, 1) : 0);
    }
    // Roll first, then decide: the dice are rolled at the start of each turn, in the open.
    public const int RerollManaCost = 1;

    // Excluded runes (already used, or the face being rerolled) are a preference: if they cover every face, they are
    // ignored. Banned runes (Draft mode) are a hard rule: they never roll, even then. A die keeps at least one face
    // because a player can only be banned from one rune.
    public static string RollRune(string className, IReadOnlyCollection<string>? excludedRunes, Random random, IReadOnlyCollection<string>? bannedRunes = null)
    {
        var excluded = excludedRunes ?? [];
        var banned = bannedRunes ?? [];
        var allowed = GetRunes(className).Where(rune => !banned.Contains(rune)).ToArray();
        if (allowed.Length == 0) allowed = GetRunes(className).ToArray();
        var runes = allowed.Where(rune => !excluded.Contains(rune)).ToArray();
        if (runes.Length == 0) runes = allowed;
        return runes[random.Next(runes.Length)];
    }

    public static string RollForm(Random random) => Forms[random.Next(Forms.Length)];

    // Fateweaver: move the D8 one face up or down.
    public static string ShiftForm(string form, int direction)
    {
        var index = Array.IndexOf(Forms, form);
        if (index < 0) return form;
        return Forms[Math.Clamp(index + Math.Sign(direction), 0, Forms.Length - 1)];
    }

    public static bool IsValidAction(string className, CombatAction action) =>
        Runes.TryGetValue(className, out var runes) && runes.Contains(action.Rune) &&
        Forms.Contains(action.Form) && FormTypes.ContainsKey(action.Form) &&
        new[] { "Break", "Flow", "Bind" }.Contains(action.State) &&
        action.D8Adjustment is >= -1 and <= 1 &&
        (className == "Fateweaver" || action.D8Adjustment == 0);

    // What one spell does this round, before it meets the other mage.
    private sealed class Spell
    {
        public string Name = "";
        public int Damage, Shield, Heal, Recoil, Mana;
        public bool Pierce, Shatter, Steal, Undying, Cleanse, SpendSoul, Ignite, Foresight, Echo;
        public int Thorns, Burn, Chill, Mark, Hex, Wither, Regen, Seed, Momentum;
        public bool Freeze, ChillBack;

        public void Add(Spell echo)
        {
            Damage = Math.Min(MaxDamage, Damage + echo.Damage); Shield = Math.Min(MaxShield, Shield + echo.Shield); Heal += echo.Heal;
            // Whether the combined hit ignores shields is set by this round's form, not the echo's.
            Shatter |= echo.Shatter; Steal |= echo.Steal; Undying |= echo.Undying; Cleanse |= echo.Cleanse; SpendSoul |= echo.SpendSoul;
            Ignite |= echo.Ignite; Foresight |= echo.Foresight; Freeze |= echo.Freeze; ChillBack |= echo.ChillBack;
            Thorns += echo.Thorns; Burn += echo.Burn; Chill = Math.Max(Chill, echo.Chill); Mark = Math.Max(Mark, echo.Mark);
            Hex = Math.Max(Hex, echo.Hex); Wither = Math.Max(Wither, echo.Wither); Regen += echo.Regen; Seed += echo.Seed;
            Momentum = Math.Max(Momentum, echo.Momentum); Mana += echo.Mana;
        }
    }

    public static CombatResult Resolve(
        string classA, CombatAction actionA, CombatPlayerState stateA,
        string classB, CombatAction actionB, CombatPlayerState stateB,
        CombatBonuses? bonusA = null, CombatBonuses? bonusB = null,
        TalismanRoundEffects? talismanA = null, TalismanRoundEffects? talismanB = null,
        TrialRoundEffects? trial = null)
    {
        // Weekly Rune Trials bend a few rules for both mages at once; None keeps the normal rules.
        var rules = trial ?? TrialRoundEffects.None;
        var classes = new[] { classA, classB };
        var actions = new[] { actionA, actionB };
        var states = new[] { stateA, stateB };
        var fx = new[] { stateA.Fx, stateB.Fx };
        var tal = new[] { talismanA ?? TalismanRoundEffects.None, talismanB ?? TalismanRoundEffects.None };
        var gear = new[] { bonusA ?? CombatBonuses.None, bonusB ?? CombatBonuses.None };
        var mana = new[]
        {
            Math.Min(ManaCap, Math.Max(0, stateA.Mana) + rules.ManaGain),
            Math.Min(ManaCap, Math.Max(0, stateB.Mana) + rules.ManaGain)
        };
        string M(int i) => i == 0 ? "Mage A" : "Mage B";

        // The clash comes first: Tiwaz needs to know who won it.
        int? clashWinner = null;
        if (actionA.State != actionB.State) clashWinner = Beats[actionA.State] == actionB.State ? 0 : 1;

        var spells = new Spell[2];
        for (var i = 0; i < 2; i++)
            spells[i] = Cast(classes[i], actions[i].Rune, actions[i].Form, states[i], states[1 - i], gear[i], clashWinner == i, echo: false);

        var logs = new List<string> { $"A: {spells[0].Name} ({actionA.Rune} + {actionA.Form}). B: {spells[1].Name} ({actionB.Rune} + {actionB.Form})." };
        var blocked = new[] { false, false };
        var bindRecoil = new[] { 0, 0 };
        if (clashWinner is int winner)
        {
            var loser = 1 - winner;
            var committed = FormTypes[actions[winner].Form] == actions[winner].State || tal[winner].CommitAnyState;
            // Iron Seal: the loser cancels the winner's bonus once per duel.
            if (committed && tal[loser].BlockWinnerBonusIfLost)
            {
                committed = false;
                blocked[loser] = true;
                logs.Add($"{M(loser)}'s Iron Seal blocked the triangle bonus.");
            }
            if (committed)
            {
                spells[winner].Damage = Math.Min(MaxDamage, spells[winner].Damage + rules.TriangleDamage);
                spells[winner].Shield = Math.Min(MaxShield, spells[winner].Shield + 2);
                if (actions[winner].State == "Bind") bindRecoil[loser] += 2;
                logs.Add($"{M(winner)} committed and gained the triangle bonus.");
            }
            if (spells[loser].Damage > 0) spells[loser].Damage = Math.Max(1, spells[loser].Damage - 1);
            // Gear: the winner's Edge sharpens the hit, the loser's Resolve softens it.
            if (spells[winner].Damage > 0)
                spells[winner].Damage = Math.Clamp(spells[winner].Damage + Math.Max(0, gear[winner].Edge) - Math.Max(0, gear[loser].Resolve), 0, MaxDamage);
            logs.Add($"{actions[winner].State} beats {actions[loser].State}.");
        }
        else logs.Add("Same state declared, so there is no triangle effect.");

        // Echo: last round's Echo spell casts again at half power, with its effect in full.
        for (var i = 0; i < 2; i++)
        {
            if (fx[i].EchoRune is not string echoRune || fx[i].EchoForm is not string echoForm) continue;
            var echo = Cast(classes[i], echoRune, echoForm, states[i], states[1 - i], gear[i], false, echo: true);
            spells[i].Add(echo);
            logs.Add($"{M(i)}'s {echo.Name} echoes.");
        }

        if (rules.NoShields) { spells[0].Shield = 0; spells[1].Shield = 0; }
        if (rules.DamageBonus > 0)
        {
            // Sudden Ruin: only spells that already hit get the extra point, so Ward still deals nothing.
            foreach (var s in spells)
                if (s.Damage > 0) s.Damage += rules.DamageBonus;
            logs.Add($"Sudden Ruin: every hit deals +{rules.DamageBonus}.");
        }

        // The spells land at the same time.
        var hp = new[] { states[0].Hp, states[1].Hp };
        var hit = new[] { 0, 0 };
        var fromEnemy = new[] { 0, 0 };
        var leftover = new[] { 0, 0 };
        var markUsed = new[] { false, false };
        var chillBack = new[] { false, false };
        for (var i = 0; i < 2; i++)
        {
            var o = 1 - i;
            var mine = spells[i];
            var theirs = spells[o];
            // No Shields: even a Frostwarden's stored shield is gone. Shatter breaks it all.
            var available = rules.NoShields || theirs.Shatter ? 0 : Math.Min(MaxShield, Math.Max(0, states[i].Shield) + mine.Shield);
            var incoming = theirs.Damage;
            if (incoming > 0 && fx[i].Mark > 0) { incoming += fx[i].Mark; markUsed[i] = true; logs.Add($"The Mark on {M(i)} adds {fx[i].Mark}."); }
            var absorbed = theirs.Pierce ? 0 : Math.Min(incoming, Math.Max(0, available - Math.Max(0, gear[o].Pierce)));
            if (absorbed > 0 && mine.ChillBack) chillBack[i] = true;
            hit[i] = incoming - absorbed;
            leftover[i] = available - absorbed;
            fromEnemy[i] += hit[i];
            hp[i] += -hit[i] - mine.Recoil - bindRecoil[i] + mine.Heal;
            if (theirs.Shatter && states[i].Shield + mine.Shield > 0) logs.Add($"{M(o)} shatters {M(i)}'s shield.");
        }
        // Thorns: hitting a thorned mage hurts.
        for (var i = 0; i < 2; i++)
            if (spells[1 - i].Thorns > 0 && spells[i].Damage > 0)
            {
                hp[i] -= spells[1 - i].Thorns;
                fromEnemy[i] += spells[1 - i].Thorns;
                logs.Add($"{M(i)} takes {spells[1 - i].Thorns} from Thorns.");
            }

        var manaAfter = new[] { Math.Min(ManaCap, mana[0] + spells[0].Mana), Math.Min(ManaCap, mana[1] + spells[1].Mana) };
        // Gebo: take 1 mana, or heal 2 when there is none to take.
        for (var i = 0; i < 2; i++)
        {
            if (!spells[i].Steal) continue;
            var o = 1 - i;
            if (manaAfter[o] > 0) { manaAfter[o]--; manaAfter[i] = Math.Min(ManaCap, manaAfter[i] + 1); logs.Add($"{M(i)} takes 1 mana from {M(o)}."); }
            else { hp[i] += 2; logs.Add($"{M(i)} heals 2 with nothing to take."); }
        }

        // End of the round: old effects tick and fade, then this round's new effects land.
        var next = new MageEffects[2];
        for (var i = 0; i < 2; i++)
        {
            var o = 1 - i;
            var e = fx[i];
            var mine = spells[i];
            var theirs = spells[o];
            var withered = e.Wither > 0;
            if (mine.Cleanse && (e.Burn + e.Chill + e.Frozen + e.Mark + e.Hex + e.Wither + e.Seed) > 0)
            {
                e = e with { Burn = 0, Chill = 0, Frozen = 0, Mark = 0, Hex = 0, Wither = 0, Seed = 0 };
                logs.Add($"{M(i)} is cleansed.");
            }
            // Dagaz cashed in this Burn already.
            if (theirs.Ignite) e = e with { Burn = 0 };
            if (e.Burn > 0) { hp[i] -= e.Burn; fromEnemy[i] += e.Burn; logs.Add($"{M(i)} burns for {e.Burn}."); }
            if (e.Seed > 0) { hp[i] -= e.Seed; fromEnemy[i] += e.Seed; logs.Add($"A Seed bursts on {M(i)} for {e.Seed}."); }
            if (e.Regen > 0) { var r = withered ? e.Regen / 2 : e.Regen; hp[i] += r; if (r > 0) logs.Add($"{M(i)} regenerates {r}."); }
            var soul = mine.SpendSoul ? 0 : e.Soul;
            if (classes[i] == "Gravebound" && fromEnemy[i] >= 4) soul = Math.Min(MageEffects.MaxSoul, soul + 1);

            var chill = Math.Max(0, e.Chill - 1);
            var frozen = Math.Max(0, e.Frozen - 1);
            if (theirs.Freeze) { frozen = Math.Max(frozen, 1); chill = 0; logs.Add($"{M(i)} is Frozen."); }
            else if (theirs.Chill > 0 || chillBack[o]) { chill = Math.Max(chill, Math.Max(theirs.Chill, chillBack[o] ? 1 : 0)); logs.Add($"{M(i)} is Chilled."); }
            var burn = Math.Min(MageEffects.MaxBurn, Math.Max(0, e.Burn - 1) + theirs.Burn);
            if (theirs.Burn > 0) logs.Add($"{M(i)} catches Burn {theirs.Burn}.");
            var mark = markUsed[i] ? 0 : e.Mark;
            if (theirs.Mark > 0) { mark = Math.Max(mark, theirs.Mark); logs.Add($"{M(i)} is Marked ({theirs.Mark})."); }
            var hex = Math.Max(0, e.Hex - 1);
            if (theirs.Hex > 0) { hex = Math.Max(hex, theirs.Hex); logs.Add($"{M(i)} is Hexed."); }
            var wither = Math.Max(0, e.Wither - 1);
            if (theirs.Wither > 0) { wither = Math.Max(wither, theirs.Wither); logs.Add($"{M(i)} Withers."); }
            if (theirs.Seed > 0) logs.Add($"{M(o)} plants a Seed ({theirs.Seed}).");
            var regen = Math.Min(MageEffects.MaxRegen, Math.Max(0, e.Regen - 1) + mine.Regen);
            var echoNext = actions[i].Form == "Echo";
            next[i] = e with
            {
                Burn = burn, Chill = chill, Frozen = frozen, Mark = mark, Hex = hex, Wither = wither, Regen = regen,
                Seed = theirs.Seed, Soul = soul, Momentum = mine.Momentum, Foresight = mine.Foresight,
                EchoRune = echoNext ? actions[i].Rune : null, EchoForm = echoNext ? actions[i].Form : null
            };
        }

        var final = new CombatPlayerState[2];
        for (var i = 0; i < 2; i++)
        {
            var value = Math.Min(rules.MaxHp, hp[i]);
            // Eihwaz: refuse to die, once per duel.
            if (value <= 0 && spells[i].Undying && !next[i].UndyingUsed)
            {
                value = 1;
                next[i] = next[i] with { UndyingUsed = true };
                logs.Add($"{M(i)} refuses to die.");
            }
            final[i] = new CombatPlayerState(
                Math.Clamp(value, 0, rules.MaxHp),
                classes[i] == "Frostwarden" && !rules.NoShields ? leftover[i] : 0,
                Math.Clamp(manaAfter[i], 0, ManaCap),
                next[i]);
        }

        var isDraw = final[0].Hp <= 0 && final[1].Hp <= 0;
        var winnerId = isDraw ? null : final[0].Hp <= 0 ? "B" : final[1].Hp <= 0 ? "A" : null;
        return new CombatResult(final[0], final[1], string.Join(" ", logs), winnerId, winnerId is null ? null : winnerId == "A" ? "B" : "A", isDraw)
        {
            ClashWinner = clashWinner,
            BonusBlockedByA = blocked[0],
            BonusBlockedByB = blocked[1],
            DamageToA = hit[0],
            DamageToB = hit[1]
        };
    }

    // One spell: the rune's numbers and effect, then the form, the class rule, gear, and the effects on the caster.
    // echo: the half-power repeat from last round's Echo, with no recoil, no mana and no further echo.
    private static Spell Cast(string className, string rune, string form, CombatPlayerState me, CombatPlayerState enemy, CombatBonuses gear, bool wonClash, bool echo)
    {
        var (damage, shield, heal, recoil) = GetRuneValues(rune);
        var s = new Spell { Name = SpellBook.Name(rune, form), Damage = damage, Shield = shield, Heal = heal, Recoil = recoil };
        var fx = me.Fx;
        var them = enemy.Fx;
        var amp = form == "Curse" ? 1 : 0;
        // Hex: the rune's effect does nothing this round. Its numbers still count.
        if (fx.Hex <= 0)
        {
            switch (rune)
            {
                case "Kenaz": s.Burn = 2 + amp; break;
                case "Sowilo": if (them.Burn > 0) s.Heal += 2 + amp; break;
                case "Nauthiz": s.Burn = 1 + amp; s.Mana += 1; break;
                case "Thurisaz": s.Thorns = 2 + amp; break;
                case "Hagalaz": s.Shatter = true; break;
                case "Dagaz": if (them.Burn > 0) { s.Damage += (2 + amp) * them.Burn; s.Ignite = true; } break;
                case "Isa": s.Chill = 1 + amp; break;
                case "Algiz": s.ChillBack = true; break;
                case "Uruz": s.Damage += Math.Max(0, me.Shield) / 2 + amp; break;
                case "Othala": s.Regen = 2 + amp; break;
                case "Berkano": s.Cleanse = true; s.Heal += amp; break;
                case "Laguz": if (them.Chill > 0) s.Freeze = true; else s.Chill = 1 + amp; break;
                case "Perthro": s.Foresight = true; s.Damage += amp; break;
                case "Ansuz": s.Hex = 1 + amp; break;
                case "Tiwaz": if (wonClash) s.Damage += 2 + amp; break;
                case "Mannaz": s.Mark = 3 + amp; break;
                case "Gebo": s.Steal = true; s.Damage += amp; break;
                case "Fehu": s.Mana += 2 + amp; break;
                case "Eihwaz": s.Undying = true; s.Heal += amp; break;
                case "Jera": s.Heal += (2 + amp) * fx.Soul; s.SpendSoul = true; break;
                case "Ingwaz": s.Seed = 4 + 2 * amp; break;
                case "Raidho": s.Damage += fx.Soul + amp; break;
                case "Ehwaz": s.Wither = 2 + amp; s.Momentum = 2; break;
                case "Wunjo": if (me.Hp < enemy.Hp) s.Damage += 2 + amp; break;
            }
        }
        // Ehwaz from last round: this spell carries on harder.
        if (fx.Momentum > 0) s.Damage += fx.Momentum;

        switch (form)
        {
            case "Bolt": s.Damage += 2; break;
            case "Nova": s.Damage += 4; s.Recoil += 3; break;
            case "Wave": s.Damage = Math.Max(1, s.Damage - 1); s.Pierce = true; break;
            case "Surge": s.Mana += 1; break;
            case "Echo": s.Echo = true; break;
            case "Ward": s.Shield += Math.Max(s.Damage, 2); s.Damage = 0; break;
            case "Drain": s.Damage = Math.Max(1, s.Damage - 1); s.Heal += s.Damage; break;
            case "Curse": s.Damage = Math.Max(0, s.Damage - 1); break;
        }

        if (className == "Gravebound" && me.Hp <= 15 && s.Damage > 0)
            s.Damage += 2;

        // Equipment: Power adds to attacks, Guard to shields, Vigor to healing, Grit softens recoil.
        if (s.Damage > 0) s.Damage += Math.Max(0, gear.Power);
        if (s.Shield > 0) s.Shield += Math.Max(0, gear.Guard);
        if (s.Heal > 0) s.Heal += Math.Max(0, gear.Vigor);
        s.Recoil = Math.Max(0, s.Recoil - Math.Max(0, gear.Grit));

        // Chill and Wither on the caster.
        if (fx.Chill > 0) { s.Damage = Math.Max(0, s.Damage - 2); s.Heal = Math.Max(0, s.Heal - 2); }
        if (fx.Wither > 0) s.Heal /= 2;

        s.Damage = Math.Min(MaxDamage, s.Damage);
        s.Shield = Math.Min(MaxShield, s.Shield);
        if (echo)
        {
            s.Damage /= 2; s.Shield /= 2; s.Heal /= 2;
            s.Recoil = 0; s.Mana = 0; s.Echo = false;
        }
        return s;
    }

    // What a rune's numbers are on their own, before the form, class and gear change them.
    public static RuneValues GetRuneValues(string rune) => rune switch
    {
        // Flamecaller
        "Kenaz" => new(4, 0, 0, 0),
        "Sowilo" => new(4, 0, 2, 0),
        "Nauthiz" => new(4, 0, 0, 0),
        "Thurisaz" => new(5, 0, 0, 1),
        "Hagalaz" => new(5, 0, 0, 2),
        "Dagaz" => new(4, 0, 0, 1),
        // Frostwarden
        "Isa" => new(4, 0, 0, 0),
        "Algiz" => new(0, 3, 0, 0),
        "Uruz" => new(4, 0, 0, 0),
        "Othala" => new(0, 3, 0, 0),
        "Berkano" => new(0, 0, 3, 0),
        "Laguz" => new(4, 0, 0, 0),
        // Fateweaver
        "Perthro" => new(4, 0, 0, 0),
        "Ansuz" => new(4, 0, 0, 0),
        "Tiwaz" => new(5, 0, 0, 0),
        "Mannaz" => new(4, 0, 0, 0),
        "Gebo" => new(4, 0, 0, 0),
        "Fehu" => new(3, 0, 0, 0),
        // Gravebound
        "Eihwaz" => new(3, 0, 1, 0),
        "Jera" => new(2, 0, 0, 0),
        "Ingwaz" => new(1, 0, 0, 0),
        "Raidho" => new(2, 0, 0, 0),
        "Ehwaz" => new(3, 0, 0, 0),
        "Wunjo" => new(4, 0, 0, 0),
        _ => new(0, 0, 0, 0)
    };

    // The rune's effect in words.
    public static string RuneEffect(string rune) => rune switch
    {
        "Kenaz" => "Burn 2",
        "Sowilo" => "heal 2 more if the enemy is Burning",
        "Nauthiz" => "Burn 1 and gain 1 mana",
        "Thurisaz" => "Thorns 2",
        "Hagalaz" => "Shatter the enemy's shield",
        "Dagaz" => "Ignite: +2 damage for each Burn on the enemy, then their Burn is spent",
        "Isa" => "Chill",
        "Algiz" => "Chill the enemy if their hit strikes your shield",
        "Uruz" => "+1 damage for every 2 shield you hold",
        "Othala" => "Regen 2",
        "Berkano" => "cleanse your bad effects",
        "Laguz" => "Chill, or Freeze if the enemy is already Chilled",
        "Perthro" => "Foresight: your next reroll is free",
        "Ansuz" => "Hex",
        "Tiwaz" => "+2 damage if you win the clash",
        "Mannaz" => "Mark 3",
        "Gebo" => "take 1 mana from the enemy, or heal 2 if they have none",
        "Fehu" => "gain 2 mana",
        "Eihwaz" => "Undying this round",
        "Jera" => "spend all Soul to heal 2 for each",
        "Ingwaz" => "Seed 4",
        "Raidho" => "+1 damage for each Soul",
        "Ehwaz" => "Wither the enemy; your next spell gets +2",
        "Wunjo" => "+2 damage if you have less HP than the enemy",
        _ => ""
    };

    // The rune's numbers and effect in words, for example "4 damage · Burn 2".
    public static string DescribeRune(string rune)
    {
        var v = GetRuneValues(rune);
        var parts = new List<string>();
        if (v.Damage > 0) parts.Add($"{v.Damage} damage");
        if (v.Shield > 0) parts.Add($"{v.Shield} shield");
        if (v.Heal > 0) parts.Add($"heal {v.Heal}");
        if (v.SelfDamage > 0) parts.Add($"{v.SelfDamage} recoil");
        var numbers = parts.Count > 0 ? string.Join(", ", parts) : "no damage";
        var effect = RuneEffect(rune);
        return effect.Length > 0 ? $"{numbers} · {effect}" : numbers;
    }
}
