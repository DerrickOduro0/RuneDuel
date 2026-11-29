// The Shade Gauntlet: a ladder of Shade duels. Shows the floors, the run in progress, the best floor reached,
// and start / continue / abandon. The rules (floors, healing, rewards) come from the server.

import { useState } from "react";
import "../gauntlet.css";
import { WorldBottomNav, WorldTopbar } from "./world";
import { ArtPic, useSceneStyle } from "./art";

const DIFFICULTY = { easy: "Easy Shade", hard: "Hard Shade", master: "Master Shade" };

function Rewards({ coins, materials }) {
  return <span className="gauntlet-rewards">
    {coins > 0 && <span className="drop-chip"><i><ArtPic kind="currency" k="coins" fallback="🪙" /></i>{coins}</span>}
    {(materials || []).map((d) => <span key={d.key} className={`drop-chip rarity-${d.rarity}`} title={d.name}><i><ArtPic kind="material" k={d.key} fallback={d.icon} /></i>{d.name} ×{d.count}</span>)}
  </span>;
}

export function GauntletScreen({ profile, gauntlet, error, busy, duel, onStart, onContinue, onAbandon, onRetry, onBack, onHome, onNavigate, onLogout }) {
  const [confirming, setConfirming] = useState(false);
  const run = gauntlet?.run;
  const last = gauntlet?.lastRun;
  const floors = gauntlet?.floors || [];
  const current = run ? floors.find((f) => f.number === run.floor) : null;
  // Another duel (ranked, practice) blocks starting a floor; the run's own duel does not.
  const otherDuel = Boolean(duel) && (!run || duel.matchId !== run.matchId);
  const scene = useSceneStyle("gauntlet");
  return <section className="home-world arena-world menu-world gauntlet-world" aria-label="Shade Gauntlet" style={scene}>
    <WorldTopbar profile={profile} onNavigate={onNavigate} onLogout={onLogout} title="Shade Gauntlet" eyebrow="PVE LADDER" onBack={onBack} />
    <section className="arena-content">
      <div className="arena-head">
        <div><span className="eyebrow">THE SHADE GAUNTLET</span><h2>{run ? `Floor ${run.floor} of ${floors.length}` : "Climb the ladder"}</h2></div>
        <button className="secondary" onClick={onBack}>Back to arena</button>
      </div>
      {error && <div className="message arena-notice" role="alert">{error} <button className="secondary" onClick={onRetry}>Try again</button></div>}
      {!gauntlet && !error && <div className="message arena-notice" role="status">Loading the Gauntlet…</div>}
      {gauntlet && <div className="arena-grid">
        <div className="gauntlet-main">
          <article className="gauntlet-run" aria-live="polite">
            {run ? <>
              <span className="eyebrow">RUN IN PROGRESS · {run.floorsCleared} CLEARED</span>
              <ArtPic kind="floor" k={current?.number} className="gauntlet-portrait" alt={current?.name} fallback={<ArtPic kind="shade" k={current?.difficulty} className="gauntlet-portrait" />} />
              <h3>{current?.name}</h3>
              <p className="gauntlet-mod">{DIFFICULTY[current?.difficulty] || "Shade"} · {current?.modifier}</p>
              <div className="gauntlet-hp" role="meter" aria-label="Your HP for this floor" aria-valuemin={0} aria-valuemax={gauntlet.maxHp} aria-valuenow={run.startHp}>
                <i style={{ width: `${(run.startHp / gauntlet.maxHp) * 100}%` }} />
                <span>{run.inDuel ? "Duel in progress" : `You start this floor on ${run.startHp} / ${gauntlet.maxHp} HP`}</span>
              </div>
              {run.coinsEarned > 0 && <p className="gauntlet-earned">Earned this run: <Rewards coins={run.coinsEarned} materials={run.materialsEarned} /></p>}
              <div className="actions">
                <button onClick={onContinue} disabled={busy || otherDuel} title={otherDuel ? "Finish or end your other duel first" : undefined}>{run.inDuel ? "Continue duel" : `Fight floor ${run.floor}`}</button>
                {confirming
                  ? <><button className="danger" onClick={() => { setConfirming(false); onAbandon(); }} disabled={busy}>Yes, abandon</button><button className="secondary" onClick={() => setConfirming(false)}>Keep climbing</button></>
                  : <button className="secondary" onClick={() => setConfirming(true)} disabled={busy}>Abandon run</button>}
              </div>
              {confirming && <p className="gauntlet-warn">The run ends here{run.inDuel ? " and the floor duel is forfeited" : ""}. You keep the rewards already earned.</p>}
            </> : <>
              <span className="eyebrow">{last ? (last.status === "won" ? "LAST RUN · CLEARED" : `LAST RUN · ${last.status.toUpperCase()} ON FLOOR ${last.floor}`) : "A NEW CHALLENGE"}</span>
              <h3>{last?.status === "won" ? "The Hollow Crown has fallen." : "Eight floors. One life."}</h3>
              <p className="gauntlet-mod">Each floor is a Shade duel that gets harder. Your HP carries between floors, and you recover {gauntlet.healBetweenFloors} HP after each win. A loss or a draw ends the run. No league points or rating change.</p>
              {last && last.coinsEarned > 0 && <p className="gauntlet-earned">Last run earned: <Rewards coins={last.coinsEarned} materials={last.materialsEarned} /></p>}
              <div className="actions"><button onClick={onStart} disabled={busy || otherDuel} title={otherDuel ? "Finish or end your other duel first" : undefined}>{last ? "Start a new run" : "Enter the Gauntlet"}</button></div>
            </>}
          </article>
          <ol className="gauntlet-floors" aria-label="Floors">
            {floors.map((f) => {
              const state = run ? (f.number < run.floor ? "is-cleared" : f.number === run.floor ? "is-current" : "is-ahead") : "is-ahead";
              return <li key={f.number} className={`gauntlet-floor ${state}`} aria-current={state === "is-current" ? "step" : undefined}>
                <span className="gauntlet-floor-num"><ArtPic kind="floor" k={f.number} className="floor-pic" fallback={state === "is-cleared" ? "✓" : f.number} /></span>
                <div className="gauntlet-floor-copy"><strong>{f.name}</strong><small>{DIFFICULTY[f.difficulty]} · {f.modifier}</small></div>
                <Rewards coins={f.rewardCoins} materials={f.rewards} />
              </li>;
            })}
          </ol>
        </div>
        <aside className="arena-standing" aria-label="Your Gauntlet record">
          <span className="eyebrow">YOUR RECORD</span>
          <strong className="standing-league">Best floor {gauntlet.bestFloor} / {floors.length}</strong>
          <dl className="standing-stats">
            <div><dt>Runs cleared</dt><dd>{gauntlet.runsWon}</dd></div>
            <div><dt>Heal per floor</dt><dd>+{gauntlet.healBetweenFloors}</dd></div>
          </dl>
          <p className="standing-note">Rewards are paid the moment you clear a floor, so a later loss never takes them back.</p>
        </aside>
      </div>}
    </section>
    <WorldBottomNav active="arena" onHome={onHome} onNavigate={onNavigate} />
  </section>;
}
