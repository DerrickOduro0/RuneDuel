# Rune Effects Rework

Status: **built**. The numbers below are the final tuned values in `CombatEngine`. Every rune + form pair also has its own spell name (`SpellBook.cs`), shown in duels, replays and the codex.

## Why change it

Each class rolls a D6 of 6 runes and everyone shares a D8 of 8 forms, which makes 24 × 8 = **192 combinations**. Today every rune is just a damage, shield, heal or recoil number:

- Three of the eight forms barely do anything. **Surge** and **Echo** have no effect at all, and **Curse** only adds +1 damage.
- Two runes from different classes feel the same whenever their numbers match.
- The classes are far apart. A simulation of the current rules (simple bots, 20,000 duels per matchup) gives:

| Win rate vs the other classes | Now |
|---|---|
| Flamecaller | **72%** |
| Frostwarden | 65% |
| Gravebound | 42% |
| Fateweaver | **21%** |

Fateweaver's runes deal 18 damage in total, against Flamecaller's 32, and nothing makes up for that gap.

## The idea

- **Every rune gets one effect** that belongs to its class and its meaning (torch burns, ice chills, fate rerolls, the seed grows).
- **Every form changes how a spell is delivered.** Surge, Echo and Curse get real jobs.
- So a combination is **rune effect × delivery**, not just a sum. Kenaz + Curse is a long burn. Laguz + Echo chills and then freezes by itself. Ingwaz + Echo plants two seeds.
- Each class owns its own effects, which makes it feel different to play:
  - **Flamecaller**: Burn and Ignite (damage over time, then cash it in).
  - **Frostwarden**: Chill and Freeze (weaker enemy spells, then locked dice).
  - **Fateweaver**: Mark, Hex and mana (set up hits, cancel effects, out-shape the opponent).
  - **Gravebound**: Soul, Seed and Undying (gets stronger by getting hurt).
- Class core rules, the Break / Flow / Bind clash triangle, mana, 30 HP, and the 12 damage and 8 shield caps all **stay as they are**.

## Effects glossary

Keep this list short. Players learn every effect from its icon and one line of text.

| Effect | What it does | Lasts |
|---|---|---|
| **Burn N** | Lose N HP at the end of the round, ignoring shields. Then Burn drops by 1. Stacks up to 6. | Until it runs out |
| **Chill** | Your next spell deals 2 less damage and heals 2 less. | 1 round |
| **Freeze** | You can't shape next turn: no reroll, no D8 pick, no talisman. Replaces Chill. | 1 turn |
| **Mark N** | The next hit you take deals +N. | Until hit |
| **Hex** | Your next rune's effect does nothing. Its numbers still count. | 1 spell |
| **Wither** | Your healing and Regen are halved. | 2 rounds |
| **Regen N** | Heal N at the end of the round, then Regen drops by 1. | Until it runs out |
| **Thorns N** | Anyone who hits you this round takes N damage. | This round |
| **Shatter** | Breaks all enemy shield, stored shield included, before your hit lands. | This hit |
| **Seed N** | Deals N damage at the end of next round, ignoring shields. | 1 round delay |
| **Soul** *(Gravebound only)* | Gain 1 Soul whenever you lose 4 or more HP in one round. Up to 5. | Until spent |
| **Undying** | If this round would kill you, you survive on 1 HP. Once per duel. | This round |

## Forms (the D8)

The clash state of each form is unchanged: Break is Bolt and Nova, Flow is Wave, Surge and Echo, and Bind is Ward, Drain and Curse.

| Form | State | Now | New |
|---|---|---|---|
| Bolt | Break | +2 damage | +2 damage *(same)* |
| Nova | Break | +4 damage, 3 recoil | +4 damage, 3 recoil *(same)* |
| Wave | Flow | −1 damage, ignores shield | −1 damage, ignores shield *(same)* |
| **Surge** | Flow | nothing | **Gain 1 mana.** |
| **Echo** | Flow | nothing | **The spell casts again next round at half power.** The rune's effect repeats in full, with no recoil and no mana. |
| Ward | Bind | damage becomes shield | damage becomes shield (min 2), and **the rune effect still happens** |
| Drain | Bind | −1 damage, heal what you deal | *(same)* |
| **Curse** | Bind | +1 damage | **−1 damage, and the rune's effect gets 1 stronger** (Burn 3 instead of 2, Hex for 2 spells, and so on). |

## The 24 runes

Numbers are the final values, tuned on the real engine (see Balance). **Bold** means the value changed from today.

### Flamecaller: risk and power
Core rule (same): every reroll costs 1 HP.

| Rune | Meaning | Numbers | Effect |
|---|---|---|---|
| Kenaz | torch | 4 dmg | **Burn 2** |
| Sowilo | sun | 4 dmg, heal 2 | **Heal 2 more if the enemy is Burning** |
| Nauthiz | need-fire | **4** dmg | **Burn 1, gain 1 mana** |
| Thurisaz | giant's thorn | **5** dmg, 1 recoil | **Thorns 2** |
| Hagalaz | hail | **5** dmg, 2 recoil | **Shatter** |
| Dagaz | breakthrough | **4** dmg, **1** recoil | **Ignite: +2 damage for each Burn on the enemy, then clear their Burn** |

### Frostwarden: defense and patience
Core rule (same): unspent shield carries over, up to 8.

| Rune | Meaning | Numbers | Effect |
|---|---|---|---|
| Isa | ice | **4** dmg | **Chill** |
| Algiz | protection | **3** shield | **If the enemy hits this shield, they are Chilled** |
| Uruz | raw strength | **4** dmg | **+1 damage for every 2 stored shield (shield bash)** |
| Othala | home | 3 shield, **no heal** | **Regen 2** |
| Berkano | growth | heal **3** | **Clear all your bad effects** |
| Laguz | water | **4** dmg | **Chill. If the enemy is already Chilled, Freeze instead** |

### Fateweaver: control
Core rule (same): once per turn, move your D8 up or down by 1.

| Rune | Meaning | Numbers | Effect |
|---|---|---|---|
| Perthro | fate | **4** dmg | **Foresight: your next reroll is free** |
| Ansuz | divine word | **4** dmg | **Hex** |
| Tiwaz | justice | **5** dmg | **+2 damage if you win the clash** |
| Mannaz | the mind | **4** dmg | **Mark 3** |
| Gebo | gift | **4** dmg | **Steal 1 mana. If they have none, heal 2** |
| Fehu | wealth | **3** dmg | **Gain 2 mana** |

### Gravebound: comeback
Core rule (same): Last Stand, at 15 HP or less every damaging spell gets +2. New: **Soul** (see glossary).

| Rune | Meaning | Numbers | Effect |
|---|---|---|---|
| Eihwaz | death and rebirth | **3** dmg, heal 1 | **Undying this round** |
| Jera | harvest | 2 dmg | **Spend all Soul: heal 2 for each** |
| Ingwaz | seed | **1** dmg | **Seed 4** |
| Raidho | the road | 2 dmg | **+1 damage for each Soul** (Soul is kept) |
| Ehwaz | carrying on | **3** dmg | **Wither the enemy, and your next spell gets +2** |
| Wunjo | last laugh | 4 dmg | **+2 damage if you have less HP than the enemy** |

## Examples of combinations that now feel different

- **Kenaz + Curse**: Burn 3, which deals 3 + 2 + 1 = 6 over three rounds. Follow it with **Dagaz** to Ignite it for burst damage.
- **Laguz + Echo**: Chill now, and the echo next round turns the Chill into Freeze. That shuts down the enemy's shaping.
- **Algiz + Ward**: a huge shield that also chills anyone who hits it. A Frostwarden keeps the shield for later.
- **Uruz + Bolt** after a few Wards: the shield bash finisher.
- **Mannaz** then **Tiwaz + Bolt**: Mark 3, then 5 + 2 + 2 + 3 when you win the clash.
- **Ansuz + Curse**: Hex for two spells, which cancels a Flamecaller's Burn or a Gravebound's Seed.
- **Ingwaz + Echo**: two Seeds in a row that both ignore shields.
- **Eihwaz + Nova** at low HP: a big all-in hit, and Undying stops the recoil from killing you.

Some combinations are deliberately weak, for example **Hagalaz + Wave**, because both already ignore shields. Weak rolls are what make mana and rerolls worth spending.

## Balance

### Targets
- Each class wins **48–52%** against the field.
- Every single matchup lands between **45% and 55%**.
- Duels last about **6–10 rounds**.
- No single rune + form combination is picked more than about twice as often as the average one.

### Results on the real engine

`ClassBalanceTests` plays 1,500 bot duels per matchup on the real `CombatEngine`. It fails the build if a class leaves 47–53% or a matchup leaves 43–57%. Current results:

| | vs Flamecaller | vs Frostwarden | vs Fateweaver | vs Gravebound | **vs field** |
|---|---|---|---|---|---|
| Flamecaller | – | 53% | 46% | 48% | **49.2%** |
| Frostwarden | 46% | – | 55% | 54% | **51.7%** |
| Fateweaver | 51% | 46% | – | 49% | **48.7%** |
| Gravebound | 55% | 46% | 49% | – | **49.8%** |

Duels last about 6 to 7 rounds, or about 10 to 12 when a Frostwarden is in them.

### First draft (Python simulation)
Same bots, 6,000 duels per matchup, using the numbers above:

| | vs Flamecaller | vs Frostwarden | vs Fateweaver | vs Gravebound | **vs field** |
|---|---|---|---|---|---|
| Flamecaller | – | 56% | 49% | 50% | **51.5%** |
| Frostwarden | 45% | – | 50% | 50% | **48.2%** |
| Fateweaver | 51% | 50% | – | 54% | **51.7%** |
| Gravebound | 49% | 51% | 47% | – | **49.1%** |

Every class is inside the 48–52% target. Flamecaller vs Frostwarden (56 / 45) sits just outside the matchup band and is the first thing to tune.

My first, untuned pass had Gravebound at 78% and Fateweaver at 19%, because Seed and Soul stacked too well and Fateweaver lacked damage. Tuning fixed that.

### What the simulator does not cover yet
These numbers point the right way, but they are not the final word:

- The bots are simple. They pick a random rune and form, declare the form's own state 60% of the time, and spend mana on the D8 only when it is clearly better. Real players use mana, rerolls and mind games better, and that favours **Fateweaver** most.
- Rerolls, talismans, gear bonuses, Weekly Trials and the Gauntlet are not included.
- Frostwarden duels run long (about 16 rounds on average across its matchups), mostly in the Frostwarden mirror. That may need a cap on stored shield or a stalemate rule.

### How to get to real balance
1. Build the simulator in C# on top of the real `CombatEngine` (the original brief planned for bot-vs-bot balance testing), with a smarter bot that spends mana and rerolls.
2. Run every matchup with **every talisman** and typical gear, and check that no talisman pushes a class out of the 45–55% band.
3. Add a balance test that fails the build if any class leaves the target band. Then a future number tweak can't quietly break balance.
4. After release, compare real win rates by class and league from match history, and re-tune the numbers.

## What building it touches
- `CombatEngine`: rune effects, new forms, status tracking, and end-of-round ticks.
- Duel state: each mage's statuses (Burn, Chill, Mark and the rest) stored on the match, plus migrations.
- `ShadeBot` and the Gauntlet floors, so the Shade understands effects.
- Duel UI: effect icons on each mage, plus the round log and replays.
- Codex text, rune descriptions and the tutorial.
- Tests for every rune effect and form.

## Open questions for you
1. Do you like these effects, or do you want different ones for any class?
2. Should Mirror Shard's flips stay the same (Bolt ↔ Nova, Wave ↔ Echo, Ward ↔ Surge, Drain ↔ Curse)?
3. Is Freeze ("can't shape next turn") too harsh, or about right?
4. Should Frostwarden's stored shield cap drop from 8 to 6 so its duels end sooner?
