// Draft mode: the ban phase before turn 1, and the strip of runes that shows banned faces greyed out during the duel.

import { useEffect, useRef, useState } from "react";
import "../draft.css";

// The six runes of a class, with their meanings, from the game content.
export function classRunes(content, className) {
  return (content?.classes || []).find((item) => item.name === className)?.runes || [];
}

// A small row of a class's runes. The banned one is greyed and struck through so players remember it can't roll.
export function RuneStrip({ runes, banned, label }) {
  if (!runes.length || !banned) return null;
  return <div className="rune-strip" aria-label={`${label}: ${banned} is banned`}>
    {runes.map((rune) => <span key={rune.name} className={rune.name === banned ? "is-banned" : ""} title={rune.name === banned ? `${rune.name} is banned this duel` : `${rune.name}: ${rune.meaning}`}>{rune.symbol}</span>)}
  </div>;
}

// Counts down locally between polls and follows the server when the two drift apart.
function useCountdown(secondsLeft) {
  const endsAt = useRef(Date.now() + secondsLeft * 1000);
  const [left, setLeft] = useState(secondsLeft);
  useEffect(() => {
    const next = Date.now() + secondsLeft * 1000;
    if (Math.abs(next - endsAt.current) > 1500) endsAt.current = next;
  }, [secondsLeft]);
  useEffect(() => {
    const id = setInterval(() => setLeft(Math.max(0, Math.ceil((endsAt.current - Date.now()) / 1000))), 250);
    return () => clearInterval(id);
  }, []);
  return left;
}

// Each player bans one of the opponent's runes. Bans stay secret until both are in; then both are shown for a moment.
export function BanScreen({ combat, content, onBan, onRefresh, revealed, onContinue }) {
  const draft = combat.draft;
  const runes = classRunes(content, combat.opponentClass);
  const myRunes = classRunes(content, combat.myClass);
  const meaning = (list, name) => list.find((rune) => rune.name === name)?.meaning || "";
  const [choice, setChoice] = useState("");
  const [sending, setSending] = useState(false);
  const left = useCountdown(draft.secondsLeft ?? 0);
  const locked = Boolean(draft.myBan);
  const total = draft.banSeconds || 20;

  // The opponent's ban and the end of the phase only come from the server, so keep asking while the phase runs.
  useEffect(() => {
    if (revealed) return undefined;
    const id = setInterval(() => { onRefresh(); }, 1000);
    return () => clearInterval(id);
  }, [revealed, combat.matchId]);

  async function confirm() {
    if (!choice || locked || sending) return;
    setSending(true);
    await onBan(choice);
    setSending(false);
  }

  const shown = draft.opponentRunes?.length ? draft.opponentRunes.map((r) => ({ name: r.rune, symbol: r.symbol, meaning: meaning(runes, r.rune) })) : runes;
  const fraction = Math.min(1, left / total);
  return <section className="ban-screen menu-world" aria-labelledby="ban-title">
    <div className="ban-card">
      <span className="eyebrow">DRAFT DUEL · {revealed ? "BANS REVEALED" : "BAN PHASE"}</span>
      <h2 id="ban-title">{revealed ? "The dice are set" : `Ban one of ${combat.opponent}'s runes`}</h2>
      {!revealed && <>
        <p className="ban-sub">The rune you ban never lands on {combat.opponent}'s {combat.opponentClass} die for the whole duel. They are banning one of yours too. Both bans are shown once you have both chosen.</p>
        <div className={`ban-timer ${left <= 5 && !locked ? "is-urgent" : ""}`} role="timer" aria-label={`${left} seconds left to ban`}>
          <svg viewBox="0 0 120 120" aria-hidden="true"><circle className="found-track" cx="60" cy="60" r="52" /><circle className="found-progress" cx="60" cy="60" r="52" style={{ strokeDasharray: 326.7, strokeDashoffset: 326.7 * (1 - fraction) }} /></svg>
          <strong>{left}</strong>
        </div>
        <div className="ban-grid" role="radiogroup" aria-label={`${combat.opponentClass} runes`}>
          {shown.map((rune) => {
            const picked = locked ? draft.myBan === rune.name : choice === rune.name;
            return <button type="button" key={rune.name} role="radio" aria-checked={picked} disabled={locked || sending}
              className={`ban-rune ${picked ? "is-picked" : ""}`} onClick={() => setChoice(rune.name)}>
              <b className="ban-symbol">{rune.symbol}</b><strong>{rune.name}</strong><small>{rune.meaning}</small>
            </button>;
          })}
        </div>
        {locked
          ? <p className="ban-wait" role="status">You banned <b>{draft.myBan}</b>. {draft.opponentLocked ? `${combat.opponent} has chosen too. Revealing…` : `Waiting for ${combat.opponent}…`}</p>
          : <>
              <button className="ban-confirm" onClick={confirm} disabled={!choice || sending || left <= 0}>{left <= 0 ? "Time is up…" : choice ? `Ban ${choice}` : "Pick a rune to ban"}</button>
              <p className="ban-note">{left <= 0 ? "A rune is being picked for you at random." : `If the timer runs out, a rune is picked for you at random.${draft.opponentLocked ? ` ${combat.opponent} has already chosen.` : ""}`}</p>
            </>}
      </>}
      {revealed && <>
        <div className="ban-reveal">
          <div><span className="eyebrow">YOU BANNED</span><b className="ban-symbol">{draft.myBanSymbol}</b><strong>{draft.myBan}</strong><small>{meaning(runes, draft.myBan)} · gone from {combat.opponent}'s die</small></div>
          <div><span className="eyebrow">{String(combat.opponent).toUpperCase()} BANNED</span><b className="ban-symbol">{draft.bannedFromMeSymbol}</b><strong>{draft.bannedFromMe}</strong><small>{meaning(myRunes, draft.bannedFromMe)} · gone from your die</small></div>
        </div>
        <button className="ban-confirm" onClick={onContinue}>To the duel</button>
      </>}
    </div>
  </section>;
}
