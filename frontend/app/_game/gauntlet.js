// The Shade Gauntlet, drawn as a tower: floor 1 at the bottom, the boss at the top, your floor lit in gold.
// Tap a floor to see its Shade, rule and rewards. The rules (floors, healing, rewards) come from the server.

import { useEffect, useRef, useState } from "react";
import "../gauntlet.css";
import "../battle.css";
import { WorldBottomNav, WorldTopbar } from "./world";
import { ArtPic, useSceneStyle } from "./art";
import { Ico } from "./ui";

const DIFFICULTY = { easy: "Easy Shade", hard: "Hard Shade", master: "Master Shade" };

function Rewards({ coins, materials }) {
  return <span className="gauntlet-rewards">
    {coins > 0 && <span className="drop-chip"><i><ArtPic kind="currency" k="coins" fallback="🪙" /></i>{coins}</span>}
    {(materials || []).map((d) => <span key={d.key} className={`drop-chip rarity-${d.rarity}`} title={d.name}><i><ArtPic kind="material" k={d.key} fallback={d.icon} /></i>{d.name} ×{d.count}</span>)}
  </span>;
}

// One floor on the tower: its picture (floor, then Shade), a tick once cleared, a crown for the boss.
function FloorNode({ floor, state, boss, selected, onSelect }) {
  const shade = <ArtPic kind="shade" k={floor.difficulty} className="gt-node-pic" fallback={boss ? <Ico name="crown" size={26} /> : <b className="gt-node-num">{floor.number}</b>} />;
  return <li className={`gt-row ${state} ${floor.number % 2 ? "is-left" : "is-right"}`} aria-current={state === "is-current" ? "step" : undefined}>
    <button type="button" className={`gt-node ${selected ? "is-selected" : ""} ${boss ? "is-boss" : ""}`} onClick={onSelect}
      aria-label={`Floor ${floor.number}: ${floor.name}${state === "is-cleared" ? ", cleared" : state === "is-current" ? ", your floor" : ""}`}>
      {state === "is-cleared"
        ? <Ico name="check" size={24} />
        : <ArtPic kind="floor" k={floor.number} className="gt-node-pic" alt="" fallback={shade} />}
    </button>
    <span className="gt-label">
      {state === "is-current" && <small>YOU ARE HERE</small>}
      <strong>{boss ? `Floor ${floor.number} · Boss` : `Floor ${floor.number}`}</strong>
      <em>{floor.name}</em>
    </span>
  </li>;
}

export function GauntletScreen({ profile, gauntlet, error, busy, duel, onStart, onContinue, onAbandon, onRetry, onBack, onHome, onNavigate, onLogout }) {
  const [confirming, setConfirming] = useState(false);
  const run = gauntlet?.run;
  const last = gauntlet?.lastRun;
  const floors = gauntlet?.floors || [];
  const top = floors.length ? floors[floors.length - 1].number : 0;
  const here = run?.floor || 1;
  const [picked, setPicked] = useState(null);
  const shown = floors.find((f) => f.number === (picked ?? here)) || floors[0];
  // Another duel (ranked, practice) blocks starting a floor; the run's own duel does not.
  const otherDuel = Boolean(duel) && (!run || duel.matchId !== run.matchId);
  const scene = useSceneStyle("gauntlet");
  const hp = run ? run.startHp : gauntlet?.maxHp;

  // Open the tower at your floor.
  const tower = useRef(null);
  useEffect(() => {
    tower.current?.querySelector(".gt-row.is-current, .gt-row:last-child")?.scrollIntoView({ block: "center" });
  }, [gauntlet ? here : null]);

  const stateOf = (f) => run ? (f.number < run.floor ? "is-cleared" : f.number === run.floor ? "is-current" : "is-ahead") : (f.number === 1 ? "is-current" : "is-ahead");
  const mainLabel = run ? (run.inDuel ? "Continue duel" : `Enter floor ${run.floor}`) : (last ? "Start a new run" : "Enter the Gauntlet");

  return <section className="home-world arena-world menu-world gauntlet-world" aria-label="Shade Gauntlet" style={scene}>
    <WorldTopbar profile={profile} onNavigate={onNavigate} onLogout={onLogout} title="Gauntlet" eyebrow="SHADE TOWER" onBack={onBack} />
    <section className="arena-content gt-content">
      {error && <div className="message arena-notice" role="alert">{error} <button className="secondary" onClick={onRetry}>Try again</button></div>}
      {!gauntlet && !error && <div className="message arena-notice" role="status">Loading the Gauntlet…</div>}
      {gauntlet && <div className="gt-page">
        <div className="gt-head">
          <span>Your health carries from floor to floor. Best: floor {gauntlet.bestFloor}/{top}{gauntlet.runsWon ? ` · ${gauntlet.runsWon} cleared` : ""}</span>
          <span className="gt-hp" role="meter" aria-label="Your health for the next floor" aria-valuemin={0} aria-valuemax={gauntlet.maxHp} aria-valuenow={hp}>
            <svg width="16" height="16" viewBox="0 0 24 24" aria-hidden="true"><path fill="currentColor" d="M12 21s-8-5.2-8-11a4.5 4.5 0 018-2.8A4.5 4.5 0 0120 10c0 5.8-8 11-8 11z" /></svg>{hp}/{gauntlet.maxHp}
          </span>
        </div>

        <ol className="gt-tower" ref={tower} aria-label="Floors, top floor first">
          {[...floors].reverse().map((f) => <FloorNode key={f.number} floor={f} state={stateOf(f)} boss={f.number === top} selected={shown?.number === f.number} onSelect={() => setPicked(f.number)} />)}
        </ol>

        {shown && <article className="gt-card" aria-live="polite">
          <div className="gt-card-head">
            <strong>{shown.name}</strong>
            <span className={`gt-diff is-${shown.difficulty}`}>{DIFFICULTY[shown.difficulty] || "Shade"}</span>
          </div>
          <p className="gt-rule">{shown.number === top ? "Boss floor. " : ""}{shown.modifier}</p>
          <div className="gt-reward"><span>CLEAR FOR</span><Rewards coins={shown.rewardCoins} materials={shown.rewards} /></div>
          {run && run.coinsEarned > 0 && <div className="gt-reward is-earned"><span>EARNED</span><Rewards coins={run.coinsEarned} materials={run.materialsEarned} /></div>}
          {!run && <p className="gt-intro">{last ? (last.status === "won" ? "Last run: cleared the whole tower." : `Last run ended on floor ${last.floor}.`) + " " : ""}A loss or a draw ends the run. You heal {gauntlet.healBetweenFloors} after each win, and rewards are yours the moment a floor is cleared.</p>}
          {run && shown.number !== run.floor && <p className="gt-intro">You are on floor {run.floor}.{shown.number > run.floor ? " Clear the floors below to reach this one." : " Already cleared."}</p>}
          <button type="button" className="bt-go gt-go" onClick={run ? onContinue : onStart} disabled={busy || otherDuel} title={otherDuel ? "Finish or end your other duel first" : undefined}>{mainLabel}</button>
          {run && (confirming
            ? <div className="gt-confirm"><p>The run ends here{run.inDuel ? " and the floor duel is forfeited" : ""}. You keep the rewards already earned.</p>
                <button type="button" className="danger" onClick={() => { setConfirming(false); onAbandon(); }} disabled={busy}>Yes, abandon</button>
                <button type="button" className="secondary" onClick={() => setConfirming(false)}>Keep climbing</button></div>
            : <button type="button" className="bt-link gt-abandon" onClick={() => setConfirming(true)} disabled={busy}>Abandon run</button>)}
        </article>}
      </div>}
    </section>
    <WorldBottomNav active="arena" onHome={onHome} onNavigate={onNavigate} />
  </section>;
}
