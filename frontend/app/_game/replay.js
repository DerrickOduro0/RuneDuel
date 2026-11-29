// Match replays and duel stats: step through a finished duel round by round, and see your habits over recent duels.
// Everything comes from GET /matches/{id}/replay and /me/duel-stats, told from the viewer's side ("me" and "them").

import { useCallback, useEffect, useState } from "react";
import { ResourceHud, faceOf } from "./combat";
import { Die3D, useDieSize } from "./dice";
import "../replay.css";

const STEP_MS = 2400;
const STATES = ["Break", "Flow", "Bind"];
const pct = (rate) => (rate == null ? "–" : `${Math.round(rate * 100)}%`);

// Opens the replay of one duel. loadReplay(matchId) resolves to the replay or null.
export function ReplayButton({ matchId, loadReplay, className = "secondary", label = "Watch replay" }) {
  const [open, setOpen] = useState(false);
  return <>
    <button type="button" className={`${className} replay-open`} onClick={() => setOpen(true)}>{label}</button>
    {open && <ReplayViewer matchId={matchId} loadReplay={loadReplay} onClose={() => setOpen(false)} />}
  </>;
}

export function ReplayViewer({ matchId, loadReplay, onClose }) {
  const [replay, setReplay] = useState(undefined);
  // Step 0 is the table before round one; step n shows round n and where it left both players.
  const [step, setStep] = useState(0);
  const [playing, setPlaying] = useState(false);
  const dieSize = useDieSize();
  const die = Math.min(64, Math.round(dieSize * 0.72));

  useEffect(() => {
    let live = true;
    Promise.resolve(loadReplay(matchId)).then((data) => { if (live) { setReplay(data || null); setPlaying(Boolean(data?.rounds?.length)); } }).catch(() => live && setReplay(null));
    return () => { live = false; };
  }, [matchId]);

  const last = replay?.rounds?.length || 0;
  const go = useCallback((next) => setStep(Math.max(0, Math.min(last, next))), [last]);

  useEffect(() => {
    if (!playing) return undefined;
    if (step >= last) { setPlaying(false); return undefined; }
    const timer = setTimeout(() => setStep((s) => s + 1), step === 0 ? 900 : STEP_MS);
    return () => clearTimeout(timer);
  }, [playing, step, last]);

  useEffect(() => {
    const onKey = (event) => {
      if (event.key === "Escape") onClose();
      else if (event.key === "ArrowRight") { setPlaying(false); go(step + 1); }
      else if (event.key === "ArrowLeft") { setPlaying(false); go(step - 1); }
      else if (event.key === " " && last) { event.preventDefault(); togglePlay(); }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  });

  function togglePlay() {
    // Pressing play at the end starts again from the top.
    if (!playing && step >= last) setStep(0);
    setPlaying(!playing);
  }

  const round = step > 0 ? replay?.rounds?.[step - 1] : null;
  const res = (side) => round ? { hp: round[side].hp, shield: round[side].shield ?? 0, mana: round[side].mana ?? 0 } : (side === "me" ? replay?.myStart : replay?.theirStart) || { hp: 30, shield: 0, mana: 0 };
  const mine = res("me");
  const theirs = res("them");
  const forms = replay?.forms || [];

  return <div className="replay-overlay" role="dialog" aria-modal="true" aria-label="Duel replay" onClick={(e) => { if (e.target === e.currentTarget) onClose(); }}>
    <section className="replay-panel">
      <header className="replay-head">
        <div><span className="eyebrow">REPLAY</span><h3>{replay ? `${replay.me.name} vs ${replay.them.name}` : "Duel replay"}</h3></div>
        <button type="button" className="secondary replay-close" onClick={onClose} aria-label="Close replay">✕</button>
      </header>
      {replay === undefined && <p className="muted">Loading the replay…</p>}
      {replay === null && <p className="muted">This replay could not be loaded.</p>}
      {replay && <>
        <div className="replay-huds duel">
          <ResourceHud side="player" name={`${replay.me.name} · ${replay.me.className}`} hp={mine.hp} shield={mine.shield ?? 0} mana={mine.mana ?? 0} />
          <ResourceHud side="opponent" name={`${replay.them.name} · ${replay.them.className}`} hp={theirs.hp} shield={theirs.shield ?? 0} mana={theirs.mana ?? 0} />
        </div>
        <div className={`replay-table ${round ? `clash-${round.clash}` : ""}`}>
          <ReplaySideView side={round?.me} faces={replay.me.runeFaces} forms={forms} size={die} who="mine" />
          <div className="replay-clash" aria-live="polite">
            {!round && <><strong>{last ? "The duel begins" : "No rounds were played"}</strong><small>{last ? `${last} round${last === 1 ? "" : "s"}` : replay.finalLog}</small></>}
            {round && <>
              <span className="replay-turn">Round {round.turn}</span>
              <strong>{round.clash === "won" ? "You won the clash" : round.clash === "lost" ? "You lost the clash" : "Even clash"}</strong>
              <small>{round.me.state} vs {round.them.state}</small>
            </>}
          </div>
          <ReplaySideView side={round?.them} faces={replay.them.runeFaces} forms={forms} size={die} who="theirs" />
        </div>
        {step === last && last > 0 && <p className="replay-final">{resultText(replay)} · {replay.finalLog}</p>}
        <div className="replay-controls">
          <button type="button" className="secondary" onClick={() => { setPlaying(false); go(step - 1); }} disabled={step === 0} aria-label="Previous round">◀ Prev</button>
          <button type="button" className="replay-play" onClick={togglePlay} disabled={!last} aria-label={playing ? "Pause" : "Play"}>{playing ? "❚❚ Pause" : step >= last && last ? "↺ Again" : "▶ Play"}</button>
          <button type="button" className="secondary" onClick={() => { setPlaying(false); go(step + 1); }} disabled={step >= last} aria-label="Next round">Next ▶</button>
          <input type="range" min={0} max={last} value={step} onChange={(e) => { setPlaying(false); go(Number(e.target.value)); }} aria-label="Round" />
          <span className="replay-count">{step}/{last}</span>
        </div>
        <MatchStatsView stats={replay.stats} me={replay.me.name} them={replay.them.name} />
      </>}
    </section>
  </div>;
}

function resultText(replay) {
  const r = replay.match?.result;
  return r === "win" ? "Victory" : r === "loss" ? "Defeat" : "Draw";
}

// One player's dice and declaration for the round on screen. Before round one the dice wait at rest.
function ReplaySideView({ side, faces, forms, size, who }) {
  const runeFace = side ? faceOf(faces, side.symbol) : -1;
  const formFace = side ? faceOf(forms, side.form) : -1;
  const tags = side ? [
    side.rerolled && "Rerolled",
    side.pickedForm && "Picked form",
    side.shift ? `Shifted ${side.shift > 0 ? "+1" : "−1"}` : null,
    side.talismanFired && `Talisman: ${side.talismanFired.replace(/-/g, " ")}`
  ].filter(Boolean) : [];
  return <div className={`replay-side ${who}`}>
    <div className="replay-dice">
      <Die3D kind="d6" labels={faces} face={runeFace} mode={side ? "landing" : "rest"} size={size} tone="die-rune" />
      <Die3D kind="d8" labels={forms} face={formFace} mode={side ? "landing" : "rest"} size={Math.round(size * 1.05)} tone="die-form" />
    </div>
    {side && <>
      {side.spell && <p className="replay-spell"><b>{side.spell}</b></p>}
      <p className="replay-spell">{side.rune} · {side.form}</p>
      <p><em className={`state-tag type-${side.state.toLowerCase()}`}>{side.state}</em>{side.committed && <i className="round-commit" title="Form matched state"> ★</i>}</p>
      <p className={`replay-damage ${side.damageTaken ? "is-hit" : ""}`}>{side.damageTaken ? `−${side.damageTaken} HP` : "No damage"}</p>
      {tags.length > 0 && <p className="replay-tags">{tags.map((t) => <span key={t}>{t}</span>)}</p>}
    </>}
  </div>;
}

// Side-by-side numbers for one duel.
export function MatchStatsView({ stats, me = "You", them = "Opponent" }) {
  if (!stats) return null;
  const rows = [
    ...STATES.map((s) => [`${s} played`, stats.me.states[s] ?? 0, stats.them.states[s] ?? 0]),
    ["Clashes won", stats.me.clashesWon, stats.them.clashesWon],
    ["Even clashes", stats.me.clashesEven, stats.them.clashesEven],
    ["Damage dealt", stats.me.damageDealt, stats.them.damageDealt],
    ["Damage taken", stats.me.damageTaken, stats.them.damageTaken],
    ["Biggest hit", hitText(stats.me.biggestHit), hitText(stats.them.biggestHit)],
    ["Form bonus earned", stats.me.committed, stats.them.committed]
  ];
  return <table className="replay-stats">
    <thead><tr><th scope="col">{stats.rounds} round{stats.rounds === 1 ? "" : "s"}</th><th scope="col">{me}</th><th scope="col">{them}</th></tr></thead>
    <tbody>{rows.map(([label, a, b]) => <tr key={label}><th scope="row">{label}</th><td>{a}</td><td>{b}</td></tr>)}</tbody>
  </table>;
}

const hitText = (hit) => (hit ? `${hit.damage} (round ${hit.turn})` : "–");

// The player's habits over their last duels, for the Ranks screen. loadStats(last) resolves to /me/duel-stats.
export function DuelHabits({ loadStats, last = 20 }) {
  const [stats, setStats] = useState(undefined);
  useEffect(() => { Promise.resolve(loadStats?.(last)).then((s) => setStats(s || null)).catch(() => setStats(null)); }, [last]);
  if (stats === undefined) return <p className="muted">Reading your duels…</p>;
  if (!stats || !stats.duels) return null;
  const fav = stats.favoriteState;
  return <section className="duel-habits" aria-label="Your duel habits">
    <div className="habits-head">
      <span className="eyebrow">LAST {stats.duels} DUEL{stats.duels === 1 ? "" : "S"}</span>
      <strong>{stats.wins}W · {stats.losses}L{stats.draws ? ` · ${stats.draws}D` : ""} <small>({pct(stats.winRate)} won)</small></strong>
    </div>
    {fav && <p className="habits-line">You play <b className={`state-tag type-${fav.toLowerCase()}`}>{fav}</b> {pct(stats.favoriteShare)} of the time.</p>}
    <div className="habits-bars" role="list">
      {STATES.map((s) => <div key={s} role="listitem" className={`habit-bar type-${s.toLowerCase()}`}>
        <span>{s}</span><i style={{ width: `${Math.round((stats.states[s]?.share ?? 0) * 100)}%` }} /><b>{pct(stats.states[s]?.share)}</b>
      </div>)}
    </div>
    <dl className="habits-grid">
      <div><dt>Struck first</dt><dd>{pct(stats.struckFirst.winRate)}<small> won of {stats.struckFirst.duels}</small></dd></div>
      <div><dt>Fell behind on HP</dt><dd>{pct(stats.trailed.winRate)}<small> won of {stats.trailed.duels}</small></dd></div>
    </dl>
    {stats.matchups.length > 0 && <table className="replay-stats habits-matchups">
      <thead><tr><th scope="col">Matchup</th><th scope="col">Duels</th><th scope="col">Won</th></tr></thead>
      <tbody>{stats.matchups.map((m) => <tr key={`${m.myClass}-${m.opponentClass}`}><th scope="row">{m.myClass} vs {m.opponentClass}</th><td>{m.duels}</td><td>{pct(m.winRate)}</td></tr>)}</tbody>
    </table>}
  </section>;
}
