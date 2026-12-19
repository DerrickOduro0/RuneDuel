// The duel screen: the arena, your tiles and the three rune stones, health and mana, talismans, turn timer, tutorial coach.

import { useEffect, useRef, useState } from "react";
import { CodexPanel } from "./codex";
import { Die3D, useDieSize } from "./dice";
import { ResultSummary } from "./ranks";
import { MageFigure, StatChips, TalismanMedal } from "./ui";
import { pollEvery, useLiveChange } from "./live";
import { DEFAULT_SETTINGS } from "./world";
import { BanScreen, RuneStrip, classRunes } from "./draft";
import { sfx } from "./sfx";

/* ---------- the ring of three circles ---------- */
// Icons are artwork, so they stay in the client. What each state beats comes from the server.
export const STATE_ICONS = {
  Break: "M13 2L4 14h6l-1 8 9-12h-6z",
  Flow: "M2 12c3-6 6-6 10 0s7 6 10 0 M2 17c3-5 6-5 10 0s7 5 10 0",
  Bind: "M9 6a5 5 0 1 0 0 10 5 5 0 0 0 0-10z M15 8a5 5 0 1 1 0 10 5 5 0 0 1 0-10z"
};

export const RING_ORDER = ["Break", "Flow", "Bind"];

// Break beats Flow, Flow beats Bind, Bind beats Break.
export const beats = (a, b) => (a === "Break" && b === "Flow") || (a === "Flow" && b === "Bind") || (a === "Bind" && b === "Break");

export const ringArrows = [-30, 90, 210].map((deg) => {
  const r = deg * Math.PI / 180;
  return { x: 50 + 30 * Math.cos(r), y: 50 + 30 * Math.sin(r), rot: deg + 90 };
});

export function StateRing({ states, info = [], value, locked, onPick, onReopen, ready, bonus, pending }) {
  const merged = Boolean(value);
  return <div className={`state-ring ${merged ? "is-merged" : "is-open"} ${ready ? "is-ready" : ""}`} data-mode={merged ? "merged" : "open"}>
    <svg className="ring-links" viewBox="0 0 100 100" aria-hidden="true">
      <circle className="ring-track" cx="50" cy="50" r="30" />
      {ringArrows.map((a, i) => <path key={i} className="ring-arrow" d="M-2.2 -2.6L2.8 0L-2.2 2.6Z" transform={`translate(${a.x} ${a.y}) rotate(${a.rot})`} />)}
    </svg>
    <span className="ring-seal" aria-hidden="true" />
    {pending && <svg className="ring-timer" viewBox="0 0 100 100" aria-hidden="true"><circle cx="50" cy="50" r="46" style={{ animationDuration: `${LOCK_DELAY_MS}ms` }} /></svg>}
    {RING_ORDER.filter((name) => states.includes(name)).map((name) => {
      const rule = info.find((item) => item.name === name);
      const meta = { hint: rule ? `beats ${rule.beats}` : "", lose: rule ? `loses to ${rule.losesTo}` : "", icon: STATE_ICONS[name] };
      const chosen = value === name;
      return <button type="button" key={name} data-state={name} data-chosen={chosen ? "true" : "false"} className="ring-node"
        aria-pressed={chosen} disabled={locked && !chosen}
        aria-label={`${name}: ${meta.hint}, ${meta.lose}${bonus === name ? ". Your form's state, +2 if you win the clash" : ""}${chosen && !locked ? ". Press again to take it back" : ""}`}
        onClick={() => (merged ? (!locked && chosen ? onReopen() : undefined) : onPick(name))}>
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d={meta.icon} /></svg>
        <b>{name}</b>
        {bonus === name && !locked && <em className="ring-bonus" aria-hidden="true">+2</em>}
      </button>;
    })}
  </div>;
}

// How long the clash reveal plays before the spells land, in ms. Skipped with Reduce motion.
export const CLASH_MS = 1050;

// The moment both declared states are shown: they fly in from each side, slam together, and the loser breaks.
export function ClashReveal({ clash }) {
  const word = clash.result === "won" ? "Clash won" : clash.result === "lost" ? "Clash lost" : "Even clash";
  const medal = (side, name) => <span className={`clash-medal clash-${side} type-${String(name || "none").toLowerCase()}`}>
    {STATE_ICONS[name] && <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d={STATE_ICONS[name]} /></svg>}
    <b>{name || "?"}</b>
  </span>;
  return <div className={`clash-reveal is-${clash.result}`} role="status" aria-label={`${clash.mine || "No state"} against ${clash.theirs || "no state"}: ${word}`}>
    <i className="clash-flash" aria-hidden="true" />
    {medal("me", clash.mine)}
    {medal("opp", clash.theirs)}
    <strong className="clash-word" aria-hidden="true">{word}</strong>
  </div>;
}

// The three rune stones you declare with: big, in thumb reach. The stone your form wants glows with its +2.
// Tap one and it is sealed after a short pause; tap it again in that pause to take it back.
export function RuneStones({ states, info = [], value, locked, onPick, bonus, pending }) {
  return <div className={`dz-stones ${value ? "has-choice" : ""}`} role="group" aria-label="Declare a state">
    {RING_ORDER.filter((name) => states.includes(name)).map((name, index) => {
      const rule = info.find((item) => item.name === name);
      const chosen = value === name;
      const plus = bonus === name && !locked;
      return <button type="button" key={name} data-state={name} className={`dz-stone stone-${name.toLowerCase()} ${chosen ? "is-chosen" : ""} ${plus ? "is-bonus" : ""}`}
        aria-pressed={chosen} disabled={locked && !chosen}
        aria-label={`${name}${rule ? `: beats ${rule.beats}, loses to ${rule.losesTo}` : ""}${plus ? ". Your form's state, +2 if you win the clash" : ""}${chosen && !locked ? ". Press again to take it back" : ""}. Key ${index + 1}`}
        onClick={() => !locked && onPick(name)}>
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d={STATE_ICONS[name]} /></svg>
        <b>{name}</b>
        {rule && <small>beats {rule.beats}</small>}
        {plus && <em className="dz-plus" aria-hidden="true">+2</em>}
        {chosen && pending && <i className="dz-seal" style={{ animationDuration: `${LOCK_DELAY_MS}ms` }} aria-hidden="true" />}
      </button>;
    })}
  </div>;
}

// The first part of a spell's text, shortened for the tile: "5 damage, 2 recoil · Shatter…" becomes "5 dmg, 2 recoil".
export function shortSpell(text) {
  if (!text) return "";
  const parts = String(text).split(" · ");
  const head = parts[0].replace(/\bdamage\b/g, "dmg");
  return parts.length > 1 ? `${head} · +${parts.length - 1} more` : head;
}

export function normalizeRoll(roll) {
  if (!roll) return null;
  return { rune: roll.rune ?? roll.Rune ?? "", symbol: roll.symbol ?? roll.Symbol ?? "", form: roll.form ?? roll.Form ?? "", spell: roll.spell ?? roll.Spell ?? "", state: roll.state ?? roll.State ?? "", picked: Boolean(roll.picked ?? roll.Picked) };
}

export const rollKey = (combat) => {
  const a = normalizeRoll(combat.lastRoll);
  const b = normalizeRoll(combat.opponentRoll);
  return `${combat.turn}|${a?.symbol || ""}${a?.form || ""}|${b?.symbol || ""}${b?.form || ""}`;
};

export const faceOf = (list, value) => {
  if (!value) return -1;
  const wanted = String(value).toLowerCase();
  return list.findIndex((item) => String(item).toLowerCase() === wanted);
};

export const MAX_HP = 30;

// Vibrates the phone (Android browsers and installed apps). Does nothing where vibration is not supported.
export function buzz(pattern) {
  try { if (typeof navigator !== "undefined" && navigator.vibrate) navigator.vibrate(pattern); } catch { /* not allowed here */ }
}

export const MAX_SHIELD = 8;

// The lasting rune effects on a mage (Burn, Chill, Soul...). Each badge carries its rule as a tooltip.
export function EffectBadges({ effects }) {
  if (!effects?.length) return null;
  return <ul className="fx-badges" aria-label="Effects">
    {effects.map((e) => <li key={e.key} className={`fx-badge fx-${e.key}`} title={e.text} tabIndex={0}>
      <span>{e.name}</span>{e.value > 1 || ["burn", "mark", "regen", "seed", "soul", "momentum"].includes(e.key) ? <b>{e.value}</b> : null}
    </li>)}
  </ul>;
}

// maxHp: lower in a Glass Mages trial, so the bar still starts full.
export function ResourceHud({ side, name, sub, hp, shield, mana, manaCap = 5, maxHp = MAX_HP, effects }) {
  const hpPct = Math.max(0, Math.min(100, hp / maxHp * 100));
  return <div className={`combat-health-hud hud-plate ${side}-hud ${hp <= maxHp / 3 ? "is-low" : ""}`}>
    <strong className="hud-name">{name}{sub && <small className="hud-sub"><i className="hud-sep"> · </i>{sub}</small>}</strong>
    <div className="hp-bar" role="meter" aria-label="Health" aria-valuemin={0} aria-valuemax={maxHp} aria-valuenow={hp}>
      <i className="hp-fill" style={{ width: `${hpPct}%` }} />
      <span className="hp-text">{hp} <small>/ {maxHp}</small></span>
    </div>
    <div className="hud-pools">
      <div className="mana-pool" role="meter" aria-label="Mana" aria-valuemin={0} aria-valuemax={manaCap} aria-valuenow={mana}>
        <span className="pool-label">Mana</span>
        {Array.from({ length: manaCap }, (_, i) => <i key={i} className={`mana-gem ${i < mana ? "is-full" : ""}`} />)}
        <b className="pool-count">{mana}/{manaCap}</b>
      </div>
      <div className={`shield-badge ${shield > 0 ? "is-up" : ""}`} role="meter" aria-label="Shield" aria-valuemin={0} aria-valuemax={MAX_SHIELD} aria-valuenow={shield} title={`Shield ${shield} of ${MAX_SHIELD}: blocks damage before health`}>
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 2l8 3v6c0 5-3.4 9.4-8 11-4.6-1.6-8-6-8-11V5z" /></svg>
        <b>{shield}</b>
        <span className="pool-label">Shield</span>
      </div>
    </div>
    <EffectBadges effects={effects} />
  </div>;
}

// The state that beats each one: Bind beats Break, Break beats Flow, Flow beats Bind.
export const COUNTER = { Break: "Bind", Flow: "Break", Bind: "Flow" };

// What to try during the class lesson, and where on the screen it is. The rule itself comes from the server.
const CLASS_LESSON = {
  Flamecaller: { target: ".dz-shape", text: "Your reroll costs 1 HP instead of mana. Try it now." },
  Frostwarden: { target: ".player-hud .shield-badge", text: "Shield you raise and do not use stays on your plate for the next turn." },
  Fateweaver: { target: ".dz-shape", text: "Try the −1 and +1 buttons to shift your D8 one face for free." },
  Gravebound: { target: ".player-hud .hp-bar", text: "Watch your health: once it is at half or less, your spells hit harder." }
};

// The tutorial is a scripted duel that teaches one idea per round, in this order. The server's tutorial Shade
// declares so each round's situation really comes up: an even first clash, a won clash in round 2, a Shade that
// plays its form's state in round 3, and so on. A round's cards appear once its dice have settled, and the last
// card of each round waits for the player to declare. Titles and text may be functions of the table (see coachTable).
export const TUTORIAL_LESSONS = [
  { turn: 1, name: "Your dice", cards: [
    { target: null, title: "Six rounds, six lessons", text: () => "This training duel teaches one idea each round. First, your dice. Both mages roll in the open at the start of every turn." },
    { target: ".dz-tile", title: "Your rune die", text: (t) => `The D6 rolled ${t.mine.rune}${t.runeEffect ? `: ${t.runeEffect}` : ""}. Your rune sets how strong the spell is. Tap this tile any time to read the whole spell.` },
    { target: ".dz-form", title: "Your form die", text: (t) => `The D8 rolled ${t.mine.form}${t.formBlurb ? `: ${t.formBlurb}` : ""}. The tag shows the state this form wants: ${t.myCommit}.` },
    { target: ".dz-stones", title: "Declare", text: (t) => `Tap the ${t.myCommit} stone to declare it. Tap it again within a moment to take it back.`, waitFor: "submit" }
  ] },
  { turn: 2, name: "The triangle", cards: [
    { target: ".dz-stones", title: "Break, Flow, Bind", text: () => "Last round you both declared the same state, so there was no clash. Now the triangle: Break beats Flow, Flow beats Bind, and Bind beats Break." },
    { target: ".dz-stones", title: "The +2", text: (t) => `Win the clash with the state your form wants and you gain +2 damage and +2 shield, and the loser's spell loses 1. Your ${t.mine.form} wants ${t.myCommit}, marked +2 on its stone. Declare it.`, waitFor: "submit" }
  ] },
  { turn: 3, name: "Reading the Shade", cards: [
    { target: ".dz-foe", title: "Read the Shade", text: (t) => `The Shade's dice are on the table too. Its ${t.theirs.form} wants ${t.theirCommit}, and mages like to chase their +2. The dots on its card show what it played before.` },
    { target: ".dz-stones", title: "Counter it", text: (t) => `What beats ${t.theirCommit}? ${t.counter}. Declare ${t.counter}: winning the clash matters more than your own +2.`, waitFor: "submit" }
  ] },
  { turn: 4, name: "Shaping with mana", cards: [
    { target: ".player-hud .mana-pool", title: "Mana", text: (t) => `You have ${t.mana} mana. You gain 1 after every round, up to ${t.manaCap}.` },
    { target: ".dz-shape", title: "Shape your dice", text: (t) => `${t.rerollText} Or pick your D8 face for ${t.pickCost} mana, so it wants the state you plan to declare. The Shade sees whatever you shape. Try picking a form, then declare its state.`, waitFor: "submit" }
  ] },
  { turn: 5, name: "Your class", cards: [
    { target: (t) => t.classTarget, title: (t) => `Your class: ${t.className}`, text: (t) => `${t.coreRule} ${t.guide}` },
    { target: ".dz-stones", title: "Use your rule", text: (t) => `${t.classTry} The Shade reads its own dice again: it shows ${t.theirCommit}. Declare when you are ready.`, waitFor: "submit" }
  ] },
  { turn: 6, name: "Talismans", cards: [
    { target: ".dz-tray .duel-talisman", title: (t) => t.talisman ? `Talisman: ${t.talisman.name}` : "Talismans", text: (t) => `A talisman bends one rule. ${t.talisman ? `${t.talisman.name}: ${t.talisman.effect} ${t.talisman.drawback || ""} This one is lent to you for the lesson.` : "Equip one from your Character screen."}` },
    { target: ".dz-stones", title: "Use it", text: (t) => t.canUseTalisman ? "Press Use on your talisman, then declare any state." : t.talisman && t.talisman.chargesLeft === 0 ? "You have already spent it this duel: most talismans have only a charge or two, so pick your moment. Declare any state." : "You are short of mana to use it this turn, which is a lesson too: save mana for the turn that matters. Declare any state.", waitFor: "submit" }
  ] },
  { turn: 7, name: "Finish the duel", cards: [
    { target: null, title: "That is the whole game", text: () => "Dice, the triangle, reading, shaping, your class and talismans. Now finish the Shade. You can open the Codex any time from the pause menu (Ⅱ), the Home screen or the Arena.", action: "Let's go" }
  ] }
];

export const TUTORIAL_CARDS = TUTORIAL_LESSONS.flatMap((lesson, index) => lesson.cards.map((card) => ({ ...card, turn: lesson.turn, lesson: lesson.name, lessonNumber: index + 1 })));
export const TUTORIAL_LESSON_COUNT = TUTORIAL_LESSONS.length - 1;
// The first card for a turn, so a tutorial that is resumed (or played ahead of the coach) catches up.
export const tutorialCardFor = (turn) => TUTORIAL_CARDS.findIndex((card) => card.turn >= turn);
// A Tower floor duel, or one left over from the retired Shade Gauntlet (both are climbs; both lead back to the Tower).
const isClimb = (combat) => combat.mode === "tower" || combat.mode === "gauntlet";

const resolveText = (value, table) => (typeof value === "function" ? value(table) : value);

export function Coach({ eyebrow, target, title, text, action, waiting, onNext, onSkip }) {
  const [rect, setRect] = useState(null);
  const [cardHeight, setCardHeight] = useState(220);
  const cardRef = useRef(null);
  useEffect(() => {
    const update = () => {
      if (cardRef.current) setCardHeight(cardRef.current.offsetHeight || 220);
      const el = target ? document.querySelector(target) : null;
      const r = el?.getBoundingClientRect();
      setRect(r && r.width > 0 ? { left: r.left, top: r.top, width: r.width, height: r.height } : null);
    };
    update();
    const id = setInterval(update, 250);
    window.addEventListener("resize", update);
    return () => { clearInterval(id); window.removeEventListener("resize", update); };
  }, [target]);
  const pad = 8;
  const hole = rect && { left: rect.left - pad, top: rect.top - pad, width: rect.width + pad * 2, height: rect.height + pad * 2 };
  const vh = typeof window !== "undefined" ? window.innerHeight : 800;
  const vw = typeof window !== "undefined" ? window.innerWidth : 1200;
  const cardWidth = Math.min(360, vw - 24);
  let cardStyle = { left: "50%", top: "50%", transform: "translate(-50%, -50%)", width: cardWidth };
  if (hole) {
    const below = hole.top + hole.height + 12;
    const left = Math.min(Math.max(12, hole.left + hole.width / 2 - cardWidth / 2), vw - cardWidth - 12);
    cardStyle = below + cardHeight + 12 < vh ? { left, top: below, width: cardWidth } : { left, top: Math.max(12, hole.top - 12 - cardHeight), width: cardWidth };
  }
  return <div className="coach" role="dialog" aria-live="polite" aria-label="Tutorial">
    {hole ? <div className="coach-hole" style={hole} /> : <div className="coach-dim" />}
    <div className="coach-card" ref={cardRef} style={cardStyle}>
      <span className="eyebrow">{eyebrow}</span>
      <h3>{title}</h3>
      <p>{text}</p>
      <div className="coach-actions">
        {!waiting && <button type="button" onClick={onNext}>{action || "Next"}</button>}
        {waiting && <span className="coach-waiting">{waiting}</span>}
        <button type="button" className="secondary" onClick={onSkip}>Skip tutorial</button>
      </div>
    </div>
  </div>;
}

export function diceView(dice) {
  if (!dice) return null;
  return { rune: dice.rune || "", symbol: dice.symbol || "", form: dice.form || "", formState: dice.formState || "", spell: dice.spell || "", spellText: dice.spellText || "", rerolled: Boolean(dice.rerolled), picked: Boolean(dice.picked), shifted: Boolean(dice.shifted) };
}

// Roll first, then decide: both players' dice are rolled in the open at the start of every turn.
// You may shape your own dice with mana, then you secretly declare Break, Flow or Bind.
// How long a tapped state waits before it is sent, so a mis-tap can be taken back.
export const LOCK_DELAY_MS = 1800;

// The talisman row on a rune card in a duel. Mine can be used; theirs is shown so you can play around it.
export function DuelTalisman({ talisman, mine, disabled, myMana, myHp, onUse }) {
  if (!talisman) return <div className="duel-talisman is-empty"><span>{mine ? "No talisman" : "No talisman"}</span></div>;
  const pips = Array.from({ length: talisman.charges || 0 }, (_, i) => <i key={i} className={i < talisman.chargesLeft ? "is-full" : ""} />);
  const cost = [talisman.manaCost ? `${talisman.manaCost}◈` : "", talisman.hpCost ? `${talisman.hpCost} HP` : ""].filter(Boolean).join(" ");
  const affordable = (myMana ?? 0) >= (talisman.manaCost || 0) && (myHp ?? 0) > (talisman.hpCost || 0);
  const canUse = mine && talisman.active && talisman.chargesLeft > 0 && !talisman.usedThisTurn && affordable && !disabled;
  const status = talisman.twinActive ? "Active this turn" : talisman.stillThisTurn ? "Dice held this turn" : talisman.freeReroll ? "Free reroll ready" : !talisman.active ? (talisman.chargesLeft > 0 || !talisman.charges ? "Triggers itself" : "Spent") : talisman.chargesLeft > 0 ? "" : "Spent";
  return <div className={`duel-talisman ${talisman.twinActive || talisman.stillThisTurn ? "is-lit" : ""} ${talisman.chargesLeft === 0 && talisman.charges ? "is-spent" : ""}`} title={`${talisman.name}: ${talisman.effect}${talisman.drawback ? ` Cost: ${talisman.drawback}` : ""}`}>
    <TalismanMedal talisman={talisman} size="sm" />
    <span className="duel-talisman-copy"><b>{talisman.name}</b>{status && <small>{status}</small>}</span>
    {pips.length > 0 && <span className="talisman-pips" aria-label={`${talisman.chargesLeft} of ${talisman.charges} charges left`}>{pips}</span>}
    {mine && talisman.active && talisman.chargesLeft > 0 && !talisman.usedThisTurn && <button type="button" className="talisman-use" disabled={!canUse} onClick={onUse} title={talisman.effect}>Use<span className="talisman-use-name"> {talisman.name}</span>{cost && <b>{cost}</b>}</button>}
  </div>;
}

export function RematchActions({ combat, onAskRematch, onFindCasual }) {
  const r = combat.rematch;
  const name = combat.opponent;
  if (r?.matchId) return <button disabled>Starting rematch…</button>;
  if (!r?.available) return combat.mode === "casual" || combat.mode === "draft" || combat.mode === "trial" ? <button className="secondary" onClick={onFindCasual}>Find another</button> : null;
  if (r.mine) return <button className="secondary" disabled>Waiting for {name}…</button>;
  if (r.theirs) return <button className="rematch-ready" onClick={onAskRematch}>Accept rematch</button>;
  return <button className="secondary" onClick={onAskRematch}>Rematch</button>;
}

// Seconds left to declare this turn. Counts down locally between polls and follows the server when they differ.
export function TurnTimer({ secondsLeft, total, turn, done }) {
  const endsAt = useRef(0);
  const [left, setLeft] = useState(secondsLeft);
  useEffect(() => {
    const next = Date.now() + secondsLeft * 1000;
    if (Math.abs(next - endsAt.current) > 1500) endsAt.current = next;
    setLeft(Math.max(0, Math.ceil((endsAt.current - Date.now()) / 1000)));
  }, [secondsLeft, turn]);
  useEffect(() => {
    const id = setInterval(() => setLeft(Math.max(0, Math.ceil((endsAt.current - Date.now()) / 1000))), 250);
    return () => clearInterval(id);
  }, []);
  const share = total > 0 ? Math.min(1, left / total) : 0;
  const low = !done && left <= 10;
  return <span className={`turn-timer${low ? " is-low" : ""}${done ? " is-done" : ""}`} role="timer" aria-label={done ? `Waiting for your opponent, ${left} seconds left` : `${left} seconds left to declare`}>
    <span className="turn-timer-text">{done ? "Waiting" : left > 0 ? "Declare" : "Time"} · {left}s</span>
    <span className="turn-timer-track" aria-hidden="true"><i style={{ width: `${share * 100}%` }} /></span>
  </span>;
}

// Draft duels open on the ban screen. Once both bans are in, the reveal shows for a moment, then the duel table.
export function CombatScreen(props) {
  const { combat } = props;
  const phase = combat.draft?.phase;
  const wasBanning = useRef(phase === "ban");
  const [revealing, setRevealing] = useState(false);
  useEffect(() => {
    if (!wasBanning.current || phase !== "done") return undefined;
    wasBanning.current = false;
    setRevealing(true);
    const id = setTimeout(() => setRevealing(false), 4000);
    return () => clearTimeout(id);
  }, [phase]);
  if (phase === "ban" || revealing)
    return <BanScreen combat={combat} content={props.content} onBan={props.onBan} onRefresh={props.onRefresh} revealed={phase !== "ban"} onContinue={() => setRevealing(false)} />;
  return <DuelTable {...props} />;
}

function DuelTable({ settings = DEFAULT_SETTINGS, content, combat, onSubmit, onShape, onTalisman, onRefresh, onGiveUp, onClaimWin, onHome, onLeague, onRematch, onAskRematch, onFindCasual, onLoadRounds, onTutorialEnd, onTower }) {
  const tutorial = combat.practice === "tutorial";
  const [coachStep, setCoachStep] = useState(tutorial ? tutorialCardFor(combat.turn) : -1);
  const [codexOpen, setCodexOpen] = useState(false);
  const tutorialEnded = useRef(false);
  const [state, setState] = useState("");
  const [submitted, setSubmitted] = useState(Boolean(combat.waitingForOpponent));
  const [shown, setShown] = useState(combat);
  const [view, setView] = useState(() => ({ mine: diceView(combat.myDice), theirs: diceView(combat.opponentDice) }));
  const [modes, setModes] = useState({ myRune: "rest", myForm: "rest", oppRune: "rest", oppForm: "rest" });
  const [effects, setEffects] = useState([]);
  const [hit, setHit] = useState("");
  const [paused, setPaused] = useState(false);
  // Which spell sheet is open: "me", "opp" or none.
  const [detail, setDetail] = useState("");
  const [formOpen, setFormOpen] = useState(false);
  const [shaping, setShaping] = useState(false);
  const [anim, setAnim] = useState({ me: "idle", opp: "idle" });
  const [bolts, setBolts] = useState([]);
  const [ringReady, setRingReady] = useState(false);
  const [confirmLeave, setConfirmLeave] = useState(false);
  const [pending, setPending] = useState("");
  // Android Back during a duel: close what is open one step at a time, otherwise open the pause menu.
  const backRef = useRef({});
  backRef.current = { codexOpen, confirmLeave, paused, formOpen, detail };
  useEffect(() => {
    const onBack = () => {
      const s = backRef.current;
      if (s.detail) setDetail("");
      else if (s.codexOpen) { setCodexOpen(false); setPaused(true); }
      else if (s.formOpen) setFormOpen(false);
      else if (s.confirmLeave) setConfirmLeave(false);
      else setPaused(!s.paused);
    };
    window.addEventListener("rune:back", onBack);
    return () => window.removeEventListener("rune:back", onBack);
  }, []);
  // The short result shown over the arena after each round.
  const [banner, setBanner] = useState(null);
  // The clash reveal playing right now, if any.
  const [clash, setClash] = useState(null);
  const [shake, setShake] = useState("");
  // Effects that just landed on each side this round (burn, chill, freeze, hex, regen...), for a short flash.
  const [fxFlash, setFxFlash] = useState({ me: "", opp: "" });
  const [infoOpen, setInfoOpen] = useState("");
  const pendingTimer = useRef(null);
  const playing = useRef(false);
  const timers = useRef([]);
  const lastKey = useRef(rollKey(combat));
  const shownRef = useRef(combat);
  const viewRef = useRef(view);

  const facesFor = (name) => {
    const runes = (content?.classes || []).find((item) => item.name === name)?.runes || [];
    return runes.length ? runes.map((rune) => rune.symbol) : Array(6).fill("ᛟ");
  };
  const myFaces = facesFor(combat.myClass);
  const theirFaces = facesFor(combat.opponentClass);
  const formList = content?.forms?.length ? content.forms : (combat.forms || []).map((name, face) => ({ name, face, state: "", blurb: "" }));
  const formNames = formList.map((item) => item.name);
  const formInfo = (name) => formList.find((item) => item.name === name);
  const awayClaimSeconds = content?.rules?.awayClaimSeconds ?? 60;
  const dieSize = useDieSize();
  // Both dice share the rune card, so each is a little smaller than a lone die.
  // The dice sit small on the altar between the mages; the tiles below say what they rolled.
  const altarDie = dieSize >= 100 ? 44 : 36;
  const states = combat.states || RING_ORDER;
  const manaCap = combat.manaCap || 5;
  const pickCost = combat.formPickCost ?? 2;
  const rerollCost = combat.rerollManaCost ?? 1;
  const instant = settings.reduceMotion || settings.diceAnimation === false;

  const later = (fn, ms) => { const id = setTimeout(fn, ms); timers.current.push(id); return id; };
  const setViewBoth = (next) => { viewRef.current = next; setView(next); };
  useEffect(() => () => { timers.current.forEach(clearTimeout); clearTimeout(pendingTimer.current); }, []);
  useEffect(() => { const id = setTimeout(() => setRingReady(true), 80); return () => clearTimeout(id); }, []);

  // A round has resolved: show the dice that were played, apply the damage, then roll next turn's dice.
  useEffect(() => {
    const key = rollKey(combat);
    if (key === lastKey.current) return;
    lastKey.current = key;
    timers.current.forEach(clearTimeout);
    timers.current = [];
    playing.current = true;
    const next = combat;
    const playedMine = normalizeRoll(next.lastRoll);
    const playedTheirs = normalizeRoll(next.opponentRoll);
    setViewBoth({ mine: { ...viewRef.current.mine, ...playedMine }, theirs: { ...viewRef.current.theirs, ...playedTheirs } });
    setModes({ myRune: "landing", myForm: "landing", oppRune: "landing", oppForm: "landing" });
    // First the clash: both states fly in and meet, then the spells land. Everything after waits for it.
    const revealState = (roll) => roll?.state || "";
    const clashResult = (a, b) => (!a || !b || a === b ? "even" : beats(a, b) ? "won" : "lost");
    const C = settings.reduceMotion ? 0 : CLASH_MS;
    setClash(null);
    if (C) {
      const result = clashResult(revealState(playedMine), revealState(playedTheirs));
      setClash({ id: next.turn, mine: revealState(playedMine), theirs: revealState(playedTheirs), result });
      sfx.whoosh();
      later(() => sfx.slam(), 300);
      later(() => (result === "won" ? sfx.clashWon : result === "lost" ? sfx.clashLost : sfx.clashEven)(), 480);
      later(() => setClash(null), C);
    }
    later(() => {
      const before = shownRef.current;
      const list = [];
      if (next.opponentHp < before.opponentHp) list.push({ id: `${next.turn}-o`, side: "opp", type: "damage", big: before.opponentHp - next.opponentHp >= 6, text: `−${before.opponentHp - next.opponentHp}` });
      if (next.myHp < before.myHp) list.push({ id: `${next.turn}-m`, side: "me", type: "damage", big: before.myHp - next.myHp >= 6, text: `−${before.myHp - next.myHp}` });
      if (next.myHp > before.myHp) list.push({ id: `${next.turn}-h`, side: "me", type: "heal", text: `+${next.myHp - before.myHp}` });
      if (next.myShield > before.myShield) list.push({ id: `${next.turn}-s`, side: "me", type: "shield", text: `+${next.myShield - before.myShield} ward` });
      setEffects(settings.damageNumbers === false ? [] : list);
      const iHit = next.opponentHp < before.opponentHp;
      const theyHit = next.myHp < before.myHp;
      const dealt = Math.max(0, before.opponentHp - next.opponentHp);
      const taken = Math.max(0, before.myHp - next.myHp);
      const mineState = playedMine?.state || "";
      const theirState = playedTheirs?.state || "";
      const clash = !mineState || !theirState || mineState === theirState ? "even" : beats(mineState, theirState) ? "won" : "lost";
      const parts = [];
      if (dealt) parts.push(`You deal ${dealt}`);
      if (taken) parts.push(`You take ${taken}`);
      if (next.myHp > before.myHp) parts.push(`You heal ${next.myHp - before.myHp}`);
      if (next.myShield > before.myShield) parts.push(`+${next.myShield - before.myShield} shield`);
      const spells = [playedMine?.spell && `Your ${playedMine.spell}`, playedTheirs?.spell && `their ${playedTheirs.spell}`].filter(Boolean).join(" meets ");
      const fired = [next.myTalisman?.firedLastRound && `Your ${next.myTalisman.name}`, next.opponentTalisman?.firedLastRound && `${next.opponent}'s ${next.opponentTalisman.name}`].filter(Boolean);
      setBanner({ id: next.turn, clash, mineState, theirState, spells, detail: parts.join(" · ") || "No damage", fired });
      if (!settings.reduceMotion && Math.max(dealt, taken) >= 6) setShake(dealt >= taken ? "opp" : "me");
      // A newly landed effect flashes on the mage it landed on; the strongest one wins.
      const landed = (was, now) => {
        const had = new Set((was || []).map((e) => e.key));
        const fresh = (now || []).map((e) => e.key).filter((k) => !had.has(k));
        return ["freeze", "burn", "chill", "hex", "mark", "wither", "regen", "seed"].find((k) => fresh.includes(k)) || "";
      };
      setFxFlash({ me: landed(before.myEffects, next.myEffects), opp: landed(before.opponentEffects, next.opponentEffects) });
      // Sound: each caster's spell, then the hits, heals and wards, then the end of the duel.
      if (next.opponentHp < before.opponentHp) sfx.cast(next.myClass);
      if (next.myHp < before.myHp) later(() => sfx.cast(next.opponentClass), 90);
      if (dealt || taken) later(() => sfx.hit(Math.max(dealt, taken)), 300);
      else if (next.myShield > before.myShield) sfx.shield();
      if (next.myHp > before.myHp) later(() => sfx.heal(), 420);
      if (next.status === "finished") later(() => (next.winner === "me" ? sfx.victory : next.draw ? sfx.clashEven : sfx.defeat)(), 900);
      // A short buzz on a phone for a big hit taken, and for the end of the duel. Off with Reduce motion.
      if (!settings.reduceMotion) {
        if (next.status === "finished") buzz(next.winner === "me" ? [60, 50, 120] : next.draw ? [80] : [220]);
        else if (taken >= 5) buzz(taken >= 8 ? [50, 40, 70] : [40]);
      }
      setHit(iHit ? "opp" : theyHit ? "me" : "");
      setAnim({ me: theyHit ? "hit" : iHit || next.myShield > before.myShield ? "cast" : "idle", opp: iHit ? "hit" : theyHit ? "cast" : "idle" });
      const flying = [];
      if (iHit) flying.push({ id: `${next.turn}-b1`, from: "me", cls: next.myClass, rune: playedMine?.symbol || "" });
      if (theyHit) flying.push({ id: `${next.turn}-b2`, from: "opp", cls: next.opponentClass, rune: playedTheirs?.symbol || "" });
      setBolts(flying);
      shownRef.current = next;
      setShown(next);
    }, 450 + C);
    later(() => { setEffects([]); setHit(""); setBolts([]); setShake(""); setFxFlash({ me: "", opp: "" }); setAnim({ me: "idle", opp: "idle" }); }, 1900 + C);
    later(() => setBanner(null), (next.status === "finished" ? 1900 : 2700) + C);
    if (next.status === "finished") {
      later(() => { playing.current = false; setSubmitted(false); setState(""); }, 1900 + C);
      return;
    }
    // Next turn: the dice tumble and land on the new roll.
    later(() => { setModes({ myRune: "rolling", myForm: "rolling", oppRune: "rolling", oppForm: "rolling" }); sfx.roll(); }, 2100 + C);
    later(() => {
      setViewBoth({ mine: diceView(next.myDice), theirs: diceView(next.opponentDice) });
      setModes({ myRune: "landing", myForm: "landing", oppRune: "landing", oppForm: "landing" });
      sfx.land();
    }, 2800 + C);
    later(() => {
      setModes({ myRune: "rest", myForm: "rest", oppRune: "rest", oppForm: "rest" });
      playing.current = false;
      setState("");
      setPending("");
      setSubmitted(false);
      setFormOpen(false);
    }, 4000 + C);
  }, [combat]);

  // Shaping by either player during the turn: animate only the die that changed.
  useEffect(() => {
    if (playing.current) return;
    shownRef.current = combat;
    setShown(combat);
    setSubmitted(Boolean(combat.waitingForOpponent));
    const now = viewRef.current;
    const mine = diceView(combat.myDice);
    const theirs = diceView(combat.opponentDice);
    const changes = {};
    if (mine && now.mine && mine.symbol !== now.mine.symbol) changes.myRune = true;
    if (mine && now.mine && mine.form !== now.mine.form) changes.myForm = true;
    if (theirs && now.theirs && theirs.symbol !== now.theirs.symbol) changes.oppRune = true;
    if (theirs && now.theirs && theirs.form !== now.theirs.form) changes.oppForm = true;
    const keys = Object.keys(changes);
    if (!keys.length || !now.mine) { setViewBoth({ mine, theirs }); return; }
    setModes((current) => ({ ...current, ...Object.fromEntries(keys.map((k) => [k, "rolling"])) }));
    sfx.roll();
    later(() => {
      sfx.land();
      setViewBoth({ mine, theirs });
      setModes((current) => ({ ...current, ...Object.fromEntries(keys.map((k) => [k, "landing"])) }));
    }, 550);
    later(() => setModes((current) => ({ ...current, ...Object.fromEntries(keys.map((k) => [k, "rest"])) })), 1700);
  }, [combat]);

  // The server pushes a hint the moment the opponent moves (or a turn times out); then the table is read again.
  // Polling stays as a safety net: every 2 s without the live connection, every 10 s with it (often enough that the
  // opponent never sees this player as away).
  useLiveChange((change) => {
    if (change.kind === "resync" || (change.kind === "combat" && change.matchId === combat.matchId)) onRefresh();
  });
  useEffect(() => {
    if (combat.winner || combat.status === "finished") return undefined;
    const timer = pollEvery(() => { onRefresh(); }, 2000, 10000);
    return () => clearInterval(timer);
  }, [combat.winner, combat.status, combat.matchId]);

  // After a casual or friend duel, keep watching for the opponent's rematch answer while the window is open.
  const rematchOpen = combat.status === "finished" && combat.rematch?.available;
  useEffect(() => {
    if (!rematchOpen) return undefined;
    const timer = pollEvery(() => { onRefresh(); }, 1500, 10000);
    return () => clearInterval(timer);
  }, [rematchOpen, combat.matchId]);

  async function shape(kind, extra = {}) {
    if (shaping) return;
    setShaping(true);
    setFormOpen(false);
    await onShape({ kind, ...extra });
    setShaping(false);
  }

  async function talismanUse() {
    if (shaping) return;
    setShaping(true);
    setFormOpen(false);
    await onTalisman?.();
    setShaping(false);
  }

  function endTutorial(finishedDuel) {
    if (tutorialEnded.current) return;
    tutorialEnded.current = true;
    setCoachStep(-1);
    onTutorialEnd?.(finishedDuel);
  }

  // Tapping a state declares it after a short pause; tapping it again in that pause takes it back.
  async function lockIn(name) {
    setPending("");
    setSubmitted(true);
    setFormOpen(false);
    sfx.seal();
    const ok = await onSubmit({ state: name });
    if (ok === false) { setSubmitted(false); setState(""); }
  }
  function choose(name) {
    if (submitted || playing.current) return;
    clearTimeout(pendingTimer.current);
    sfx.tap();
    if (pending === name) { setPending(""); setState(""); return; }
    setPending(name);
    setState(name);
    setFormOpen(false);
    pendingTimer.current = setTimeout(() => lockIn(name), LOCK_DELAY_MS);
  }

  const settling = Object.values(modes).some((mode) => mode !== "rest");
  // The tutorial coach: cards belong to a round. A card that waits for a declaration moves on by itself, and if the
  // duel has moved past a card's round (the player declared early), the coach skips ahead to the current round.
  const coach = coachStep >= 0 && coachStep < TUTORIAL_CARDS.length ? TUTORIAL_CARDS[coachStep] : null;
  useEffect(() => {
    if (!coach || playing.current) return;
    if (shown.turn > coach.turn) { const next = tutorialCardFor(shown.turn); setCoachStep(next); return; }
    if (coach.waitFor === "submit" && submitted) setCoachStep((n) => n + 1);
  }, [coach, submitted, shown.turn, modes]);
  useEffect(() => {
    if (tutorial && shown.status === "finished" && !playing.current) endTutorial(true);
  }, [tutorial, shown.status, playing.current]);
  const locked = submitted || playing.current;
  const finished = shown.status === "finished" && !playing.current;
  const mine = view.mine;
  const theirs = view.theirs;
  const myMana = shown.myMana ?? 0;
  const isFlamecaller = combat.myClass === "Flamecaller";
  // Frozen: the server refuses any shaping this turn, so the buttons go quiet too.
  const frozen = Boolean(shown.myFrozen);
  const held = Boolean(shown.myTalisman?.stillThisTurn) || frozen;
  const freeReroll = Boolean(shown.myTalisman?.freeReroll) || (shown.myEffects || []).some((e) => e.key === "foresight");
  const canReroll = !locked && !held && mine && !mine.rerolled && (freeReroll || (isFlamecaller ? shown.myHp > 1 : myMana >= rerollCost));
  const canPick = !locked && !held && mine && !mine.picked && myMana >= pickCost;
  const canShift = !locked && !held && mine && combat.myClass === "Fateweaver" && !mine.shifted && !mine.picked;
  const formIndex = mine ? formNames.indexOf(mine.form) : -1;
  const myCommit = mine?.formState || formInfo(mine?.form)?.state || "";
  const theirCommit = theirs?.formState || formInfo(theirs?.form)?.state || "";
  const tags = (dice) => [dice?.rerolled && "↻", dice?.picked && "★", dice?.shifted && "⇅"].filter(Boolean).join(" ");
  const caption = (dice) => dice?.rune ? `${dice.rune} · ${dice.form}${tags(dice) ? ` ${tags(dice)}` : ""}` : "Rolling…";
  const stateList = RING_ORDER.filter((name) => states.includes(name));
  // What the coach's text reads from the table. Rune effects and class guides come from the codex data.
  const coachTable = () => {
    const codexClass = (content?.codex?.classes || []).find((item) => item.name === combat.myClass);
    const rune = (content?.codex?.runes || []).find((item) => item.name === mine?.rune);
    const talisman = shown.myTalisman;
    const lesson = CLASS_LESSON[combat.myClass] || { target: ".combat-class-badge", text: "" };
    const rule = combat.myCoreRule || codexClass?.coreRule || "";
    return {
      mine: mine || {}, theirs: theirs || {}, myCommit, theirCommit, counter: COUNTER[theirCommit] || "",
      runeEffect: rune?.effect, formBlurb: formInfo(mine?.form)?.blurb,
      mana: myMana, manaCap, pickCost,
      rerollText: isFlamecaller ? "Flamecallers reroll their rune for 1 HP instead of mana." : `Reroll your rune for ${rerollCost} mana.`,
      className: combat.myClass, coreRule: rule && !/[.!]$/.test(rule) ? `${rule}.` : rule, guide: codexClass?.guide || "",
      classTarget: lesson.target, classTry: lesson.text,
      talisman, canUseTalisman: Boolean(talisman?.active && talisman.chargesLeft > 0 && myMana >= (talisman.manaCost || 0))
    };
  };
  const coachShown = coach && !finished && shown.turn === coach.turn && !playing.current && !settling;
  // One line that sums up the table, replacing the old reading panel.
  const hint = finished ? ""
    : playing.current ? (clash ? "The states clash…" : "The spells land…")
    : pending ? `Declaring ${pending}… tap it again to take it back.`
    : !state && !submitted && mine?.form && shown.turn === 1 && !tutorial ? <>Tap a rune stone. Your {mine.form} wants <em className={`state-tag type-${myCommit.toLowerCase()}`}>{myCommit}</em> (+2) · {shown.opponent} shows <em className={`state-tag type-${theirCommit.toLowerCase()}`}>{theirCommit}</em></>
    : frozen && !submitted ? "You are Frozen: no shaping this turn. Read the table and declare."
    : submitted ? `${state || "State"} sealed. Waiting for ${shown.opponent}${shown.opponentLocked ? "" : " to declare"}…`
    : !mine?.form ? "Rolling…"
    : <>Your {mine.form} wants <em className={`state-tag type-${myCommit.toLowerCase()}`}>{myCommit}</em> for +2 · {shown.opponent} shows <em className={`state-tag type-${theirCommit.toLowerCase()}`}>{theirCommit}</em></>;

  // Keys 1, 2 and 3 declare Break, Flow and Bind.
  useEffect(() => {
    const onKey = (event) => {
      if (event.target instanceof HTMLInputElement || paused || formOpen || codexOpen || detail) return;
      const index = ["1", "2", "3"].indexOf(event.key);
      if (index >= 0 && stateList[index] && !finished) choose(stateList[index]);
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  });

  // The spell sheet: the whole spell, rune and form, for "me" or "opp". Opened by tapping a tile or the rival's card.
  const sheetSide = detail === "me" ? mine : detail === "opp" ? theirs : null;
  const foeDots = (shown.opponentHistory || []).slice(-3);
  return <section className={`duel dz ${hit ? `hit-${hit}` : ""} ${shake ? `shake shake-${shake}` : ""}`}>
    {clash && <ClashReveal key={`clash-${clash.id}`} clash={clash} />}
    <header className="dz-top">
      <div className="dz-bar">
        <button className="dz-icon pause-button" onClick={() => setPaused(true)} aria-label="Pause combat">Ⅱ</button>
        <div className="dz-title">
          <span className="dz-eyebrow">{isClimb(combat) ? `THE TOWER${combat.opponent?.includes("Floor") ? ` · ${combat.opponent.split("· ")[1]?.toUpperCase() || ""}` : ""}` : combat.practice ? `PRACTICE · ${combat.practice.toUpperCase()} SHADE` : combat.mode === "draft" ? "DRAFT DUEL" : combat.mode === "casual" ? "CASUAL DUEL" : combat.mode === "friend" ? "FRIEND DUEL" : combat.mode === "trial" ? "RUNE TRIAL" : "RANKED DUEL"}</span>
          <strong>{shown.status === "finished" ? "Duel finished" : `Turn ${shown.turn}`}</strong>
          {combat.trial && <span className="trial-badge" title={combat.trial.description}><b>{combat.trial.name}</b> {combat.trial.rule}</span>}
          {!finished && combat.status !== "finished" && typeof combat.turnSecondsLeft === "number" && <TurnTimer secondsLeft={combat.turnSecondsLeft} total={combat.turnSeconds} turn={combat.turn} done={submitted} />}
        </div>
        <button className="dz-icon" onClick={onLeague} aria-label="View league">♜</button>
      </div>
      <div className="dz-plates">
        <ResourceHud side="player" name={shown.playerName} sub={shown.myClass} hp={shown.myHp} shield={shown.myShield} mana={shown.myMana} manaCap={manaCap} maxHp={combat.trial?.maxHp} effects={shown.myEffects} />
        <ResourceHud side="opponent" name={shown.opponent} sub={shown.opponentClass} hp={shown.opponentHp} shield={shown.opponentShield} mana={shown.opponentMana} manaCap={manaCap} maxHp={combat.trial?.maxHp} effects={shown.opponentEffects} />
      </div>
    </header>

    <div className="dz-arena">
      <div className={`duelist duelist-me ${hit === "me" ? "is-hit" : ""} ${fxFlash.me ? `fx-flash fx-flash-${fxFlash.me}` : ""}`}>
        <MageFigure cls={combat.myClass} pose={finished && shown.winner === "opponent" ? "down" : finished && shown.winner === "me" ? "win" : anim.me} />
        <button type="button" className="duelist-tap" aria-label="Your class rule and gear" aria-expanded={infoOpen === "me"} onClick={() => setInfoOpen((v) => (v === "me" ? "" : "me"))} />
        {infoOpen === "me" && <div className="duelist-info is-pop" role="dialog"><b>{combat.myClass}</b><span>{combat.myCoreRule}</span><StatChips stats={combat.myGear} attributes={content?.attributes} compact /></div>}
        {effects.filter((e) => e.side === "me").map((effect) => <span key={effect.id} className={`duel-float ${effect.type} ${effect.big ? "is-big" : ""}`}>{effect.text}</span>)}
        {bolts.filter((b) => b.from === "opp").map((b) => <i key={`burst-${b.id}`} className={`spell-burst burst-${String(b.cls).toLowerCase()}`} aria-hidden="true"><i /><i /><i /><i /><i /><i /></i>)}
        {bolts.filter((b) => b.from === "opp" && b.rune).map((b) => <span key={`stamp-${b.id}`} className={`rune-stamp stamp-${String(b.cls).toLowerCase()}`} aria-hidden="true">{b.rune}</span>)}
      </div>
      <div className={`duelist duelist-opp ${hit === "opp" ? "is-hit" : ""} ${fxFlash.opp ? `fx-flash fx-flash-${fxFlash.opp}` : ""}`}>
        <MageFigure cls={combat.opponentClass} art={combat.practice ? "shade" : undefined} flip pose={finished && shown.winner === "me" ? "down" : finished && shown.winner === "opponent" ? "win" : anim.opp} />
        <button type="button" className="duelist-tap" aria-label={`${combat.opponent}'s class rule and gear`} aria-expanded={infoOpen === "opp"} onClick={() => setInfoOpen((v) => (v === "opp" ? "" : "opp"))} />
        {infoOpen === "opp" && <div className="duelist-info is-pop" role="dialog"><b>{combat.opponentClass}</b><span>{combat.opponentCoreRule}</span><StatChips stats={combat.opponentGear} attributes={content?.attributes} compact /></div>}
        {effects.filter((e) => e.side === "opp").map((effect) => <span key={effect.id} className={`duel-float ${effect.type} ${effect.big ? "is-big" : ""}`}>{effect.text}</span>)}
        {bolts.filter((b) => b.from === "me").map((b) => <i key={`burst-${b.id}`} className={`spell-burst burst-${String(b.cls).toLowerCase()}`} aria-hidden="true"><i /><i /><i /><i /><i /><i /></i>)}
        {bolts.filter((b) => b.from === "me" && b.rune).map((b) => <span key={`stamp-${b.id}`} className={`rune-stamp stamp-${String(b.cls).toLowerCase()}`} aria-hidden="true">{b.rune}</span>)}
      </div>

      {!finished && <button type="button" className="dz-foe" onClick={() => setDetail("opp")} aria-label={`${shown.opponent}'s spell: ${theirs?.spell || "rolling"}. Show details`}>
        <span className="dz-foe-glyph" aria-hidden="true">{theirs?.symbol || "·"}</span>
        <span className="dz-foe-copy">
          <b>{theirs?.spell || "Rolling…"}</b>
          <span>{theirs?.form}{theirCommit && <em className={`state-tag type-${theirCommit.toLowerCase()}`}>{theirCommit}</em>}</span>
        </span>
        <span className="dz-foe-side">
          {shown.opponentLocked ? <b className="dz-declared">Declared ✓</b> : <span className="dz-dots" aria-label={foeDots.length ? `Last played: ${foeDots.join(", ")}` : "Nothing played yet"}>{foeDots.map((st, i) => <i key={i} className={`dot-${String(st).toLowerCase()}`} />)}</span>}
          {shown.opponentTalisman && <TalismanMedal talisman={shown.opponentTalisman} size="sm" />}
        </span>
      </button>}

      <div className="dz-altar" aria-label="The dice">
        <div className="dz-dice" aria-label={`Your dice: ${caption(mine)}`}>
          <Die3D kind="d6" labels={myFaces} face={faceOf(myFaces, mine?.symbol)} mode={modes.myRune} size={altarDie} tone="die-rune" instant={instant} />
          <Die3D kind="d8" labels={formNames} face={faceOf(formNames, mine?.form)} mode={modes.myForm} size={altarDie} tone="die-form" instant={instant} />
        </div>
        <span className="dz-vs" aria-hidden="true">VS</span>
        <div className="dz-dice" aria-label={`${shown.opponent}'s dice: ${caption(theirs)}`}>
          <Die3D kind="d6" labels={theirFaces} face={faceOf(theirFaces, theirs?.symbol)} mode={modes.oppRune} size={altarDie} tone="die-rune" instant={instant} />
          <Die3D kind="d8" labels={formNames} face={faceOf(formNames, theirs?.form)} mode={modes.oppForm} size={altarDie} tone="die-form" instant={instant} />
        </div>
      </div>

      {banner && <div key={banner.id} className={`round-banner dz-banner clash-${banner.clash}`} role="status">
        <strong>{banner.detail}</strong>
        {banner.spells && <span className="round-banner-spells">{banner.spells}</span>}
        {banner.fired?.length > 0 && <span className="round-banner-talisman">{banner.fired.map((name) => <em key={name}>✦ {name} took effect</em>)}</span>}
      </div>}
      {bolts.map((bolt) => <i key={bolt.id} className={`bolt bolt-from-${bolt.from} bolt-${String(bolt.cls).toLowerCase()}`} aria-hidden="true" />)}
    </div>

    {!finished && <div className="dz-tray">
      <div className="dz-hand">
        <button type="button" className={`dz-tile tile-${String(combat.myClass).toLowerCase()}`} onClick={() => setDetail("me")} aria-label={`Your spell: ${mine?.spell || "rolling"}. Show details`}>
          <span className="dz-glyph" aria-hidden="true">{mine?.symbol || "·"}</span>
          <span className="dz-tile-copy">
            <b>{mine?.spell || "Rolling…"}</b>
            <small>{mine?.rune}{tags(mine) && <i className="rune-card-marks"> {tags(mine)}</i>}</small>
            <span className="dz-line">{shortSpell(mine?.spellText || formInfo(mine?.form)?.blurb)}</span>
          </span>
        </button>
        <button type="button" className="dz-form" onClick={() => setDetail("me")} aria-label={`Your form: ${mine?.form || "rolling"}${myCommit ? `, wants ${myCommit}` : ""}`}>
          <b>{mine?.form || "…"}</b>
          {myCommit && <em className={`state-tag type-${myCommit.toLowerCase()}`}>{myCommit} +2</em>}
        </button>
        <div className="dz-shape" role="group" aria-label="Shape your rune">
          <button type="button" disabled={!canReroll || shaping || settling || locked} onClick={() => shape("reroll")} aria-label={isFlamecaller ? "Reroll your rune for 1 HP" : `Reroll your rune for ${rerollCost} mana`}>↻<b>{mine?.rerolled ? "Done" : freeReroll ? "Free" : isFlamecaller ? "1 HP" : `${rerollCost}◈`}</b></button>
          <button type="button" disabled={!canPick || shaping || settling || locked} onClick={() => setFormOpen((value) => !value)} aria-expanded={formOpen} aria-label={`Choose your form for ${pickCost} mana`}>★<b>{mine?.picked ? "Done" : `${pickCost}◈`}</b></button>
          {combat.myClass === "Fateweaver" && <>
            <button type="button" disabled={!canShift || formIndex <= 0 || shaping || settling} onClick={() => shape("shift", { direction: -1 })} aria-label="Shift your form down one face">−1</button>
            <button type="button" disabled={!canShift || formIndex >= formNames.length - 1 || shaping || settling} onClick={() => shape("shift", { direction: 1 })} aria-label="Shift your form up one face">+1</button>
          </>}
        </div>
      </div>
      {shown.myTalisman && <DuelTalisman talisman={shown.myTalisman} mine disabled={locked || shaping || settling || frozen} myMana={myMana} myHp={shown.myHp} onUse={talismanUse} />}
      <RuneStones states={states} info={content?.states || []} value={state} locked={locked} bonus={myCommit} pending={Boolean(pending)} onPick={choose} />
      <p className="dz-tip" aria-live="polite">{hint}</p>
    </div>}

    {sheetSide && <div className="dz-sheet-scrim" onClick={(event) => { if (event.target === event.currentTarget) setDetail(""); }}>
      <div className="dz-sheet" role="dialog" aria-modal="true" aria-label={detail === "me" ? "Your spell" : `${shown.opponent}'s spell`}>
        <span className="dz-eyebrow">{detail === "me" ? "YOUR SPELL THIS TURN" : `${String(shown.opponent).toUpperCase()}'S SPELL`}</span>
        <h3><span className="dz-glyph" aria-hidden="true">{sheetSide.symbol}</span>{sheetSide.spell || "Rolling…"}</h3>
        <p className="dz-sheet-sub">{sheetSide.rune} · {sheetSide.form}{(detail === "me" ? myCommit : theirCommit) && <em className={`state-tag type-${(detail === "me" ? myCommit : theirCommit).toLowerCase()}`}>wants {detail === "me" ? myCommit : theirCommit}</em>}</p>
        {sheetSide.spellText && <p>{sheetSide.spellText}</p>}
        {formInfo(sheetSide.form)?.blurb && <p className="dz-muted">{sheetSide.form}: {formInfo(sheetSide.form).blurb}</p>}
        {detail === "opp" && <p className="dz-muted">Last played: {foeDots.length ? foeDots.join(", ") : "nothing yet"}{shown.opponentLocked ? " · has declared this turn" : ""}</p>}
        <RuneStrip runes={classRunes(content, detail === "me" ? combat.myClass : combat.opponentClass)} banned={detail === "me" ? combat.draft?.bannedFromMe : combat.draft?.myBan} label={detail === "me" ? "Your rune die" : `${combat.opponent}'s rune die`} />
        {detail === "opp" && shown.opponentTalisman && <DuelTalisman talisman={shown.opponentTalisman} />}
        <button type="button" onClick={() => setDetail("")}>Got it</button>
      </div>
    </div>}

    {!finished && combat.status !== "finished" && combat.myMissedTurns > 0 && combat.missedTurnsForfeit > 0 && !combat.opponentAway
      ? <div className="duel-log away-log" role="status">
          <span><strong>The timer ran out, so a state was picked for you.</strong> {combat.missedTurnsForfeit - combat.myMissedTurns > 0 ? `Miss ${combat.missedTurnsForfeit - combat.myMissedTurns} more ${combat.missedTurnsForfeit - combat.myMissedTurns === 1 ? "turn" : "turns"} in a row and you forfeit.` : ""}</span>
        </div>
      : null}
    {!finished && combat.status !== "finished" && combat.opponentAway
      ? <div className="duel-log away-log" role="status">
          <span><strong>{combat.opponent} has left the duel.</strong> {combat.claimWinInSeconds > 0 ? `You can claim the win in ${combat.claimWinInSeconds}s if they do not return.` : "Claim the win, or keep waiting."}</span>
          {combat.claimWinInSeconds <= 0 && <button type="button" onClick={onClaimWin}>Claim victory</button>}
        </div>
      : null}

    <footer className="duel-controls">
      {finished ? <div className={`duel-finished ${shown.draw ? "is-draw" : shown.winner === "me" ? "is-win" : "is-loss"}`}>
        <span className="duel-finished-tag">{isClimb(combat) ? "The Tower" : combat.practice ? "Practice duel" : combat.mode === "friend" ? "Friend duel" : combat.mode === "casual" ? "Casual duel" : combat.mode === "draft" ? "Draft duel" : combat.mode === "trial" ? `Rune Trial · ${combat.trial?.name || "weekly rules"}` : "Ranked duel"}</span>
        <h3>{shown.draw ? "Draw" : shown.winner === "me" ? "Victory!" : "Defeat"}</h3>
        <p>{tutorial ? "Tutorial complete. You are ready for the arena. The Codex on the Home screen has every rule if you need a reminder." : isClimb(combat) ? (shown.winner === "me" ? "Floor won. A first clear pays the floor's rewards and opens the floor above." : "The Shade holds this floor for now. Cleared floors stay cleared; try again whenever you like.") : combat.practice ? "Practice duel against the Shade. Nothing in your league or quests has changed." : combat.mode === "friend" ? "Friend duel. Nothing in your league, rating or coins has changed." : combat.mode === "casual" ? "Casual duel. No league points or rating change." : combat.mode === "draft" ? "Draft duel. No league points or rating change." : combat.mode === "trial" ? "Rune Trial. No league points or rating change; your first trial wins each week pay bonus coins." : shown.draw ? "Both mages fell together. No league points change." : "The duel is over. Here is what it changed."}</p>
        <ResultSummary combat={combat} onLoadRounds={onLoadRounds} />
        <div className="actions"><button onClick={onHome}>Return home</button>{isClimb(combat) ? <button className="secondary" onClick={onTower}>{shown.winner === "me" ? "Climb on" : "Back to the Tower"}</button> : combat.practice ? <button className="secondary" onClick={() => onRematch?.(combat.practice === "tutorial" ? "easy" : combat.practice)}>{combat.practice === "tutorial" ? "Practice more" : "Duel again"}</button> : combat.mode && combat.mode !== "ranked" ? <RematchActions combat={combat} onAskRematch={onAskRematch} onFindCasual={onFindCasual} /> : <button className="secondary" onClick={onLeague}>View ranks</button>}</div>
        {!combat.practice && combat.rematch?.available && combat.rematch.theirs && !combat.rematch.mine && <p className="rematch-note">{combat.opponent} wants a rematch.</p>}
      </div> : null}
    </footer>
    {formOpen && !locked && <div className="form-sheet" role="dialog" aria-label="Choose your D8 face">
      <div className="form-sheet-card">
        <header><div><span className="eyebrow">MANA · {shown.myMana}/{manaCap}</span><h3>Choose your form</h3><p>Costs {pickCost} mana. Your D8 turns to this face.</p></div><button className="modal-close" type="button" onClick={() => setFormOpen(false)} aria-label="Close">✕</button></header>
        <div className="form-grid">
          {formList.map(({ name: form, state: formState, blurb }) => <button type="button" key={form} className={`form-chip type-${String(formState).toLowerCase()} ${mine?.form === form ? "is-chosen" : ""}`} onClick={() => shape("pick", { form })}><b>{form}</b><small>{formState}{blurb ? ` · ${blurb}` : ""}</small></button>)}
        </div>
      </div>
    </div>}
    {coachShown && (() => {
      const table = coachTable();
      return <Coach
        eyebrow={coach.lessonNumber <= TUTORIAL_LESSON_COUNT ? `LESSON ${coach.lessonNumber} / ${TUTORIAL_LESSON_COUNT} · ${coach.lesson.toUpperCase()}` : "TUTORIAL"}
        target={resolveText(coach.target, table)} title={resolveText(coach.title, table)} text={resolveText(coach.text, table)} action={coach.action}
        waiting={coach.waitFor === "submit" ? "Tap a rune stone to declare" : ""}
        onNext={() => setCoachStep((n) => (n + 1 >= TUTORIAL_CARDS.length ? -1 : n + 1))}
        onSkip={() => endTutorial(false)} />;
    })()}
    {paused && <div className="pause-overlay" role="dialog" aria-modal="true" aria-label="Pause menu"><div className="pause-menu"><span className="eyebrow">RUNE DUEL</span><h2>Paused</h2>
      {confirmLeave
        ? <><p className="muted">{isClimb(combat) ? "Forfeiting counts as a loss on this floor. Floors you have cleared stay cleared." : combat.practice ? "This is only practice. Ending it changes nothing in your league." : `Forfeiting counts as a loss and gives ${combat.opponent} the win.`}</p><button className="danger" onClick={() => { setConfirmLeave(false); setPaused(false); onGiveUp(); }}>Yes, forfeit</button><button className="secondary" onClick={() => setConfirmLeave(false)}>Back</button></>
        : <><p className="muted">{combat.practice ? "You can step away and continue this practice duel from the home screen." : `You can step away and continue this duel from the home screen. If you are gone for more than ${awayClaimSeconds} seconds, your opponent may claim the win.`}</p><button onClick={() => setPaused(false)}>Resume battle</button><button className="secondary" onClick={() => { setPaused(false); setCodexOpen(true); }}>Codex</button><button className="secondary" onClick={onHome}>Step away</button><button className="secondary" onClick={() => setConfirmLeave(true)}>Forfeit match</button></>}
    </div></div>}
    {/* The codex replaces the pause menu while it is open, and closing it returns there. */}
    {codexOpen && <CodexPanel content={content} onClose={() => { setCodexOpen(false); setPaused(true); }} />}
  </section>;
}
