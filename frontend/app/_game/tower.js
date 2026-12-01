// The Tower: up to 100 floors of Shade duels, drawn bottom to top with the floor to beat lit up.
// Cleared floors stay cleared and can be fought again; first-clear rewards are paid once. Floors the admin has not
// built yet show as one "coming soon" block above the last built floor. Rules and progress come from the server.

import { useEffect, useMemo, useRef, useState } from "react";
import "../tower.css";
import { WorldBottomNav, WorldTopbar } from "./world";
import { ArtPic, useSceneStyle } from "./art";
import { Ico } from "./ui";

const SHADE = { easy: "Easy Shade", hard: "Hard Shade", master: "Master Shade" };

function Rewards({ coins, gems, materials }) {
  return <span className="tw-rewards">
    {coins > 0 && <span className="drop-chip"><i><ArtPic kind="currency" k="coins" fallback="🪙" /></i>{coins}</span>}
    {gems > 0 && <span className="drop-chip"><i><ArtPic kind="currency" k="gems" fallback="💎" /></i>{gems}</span>}
    {(materials || []).map((d) => <span key={d.key} className={`drop-chip rarity-${d.rarity}`} title={d.name}><i><ArtPic kind="material" k={d.key} fallback={d.icon} /></i>{d.name} ×{d.count}</span>)}
  </span>;
}

// One floor: its uploaded picture (or the Shade's, or its number), a tick once cleared, a lock above the climb.
function FloorNode({ entry, selected, onSelect, active }) {
  const { number, state, floor } = entry;
  const fallback = <ArtPic kind="shade" k={floor.difficulty} className="tw-node-pic" fallback={<b className="tw-node-num">{number}</b>} />;
  const label = `Floor ${number}: ${floor.name}${state === "cleared" ? ", cleared" : state === "open" ? ", the floor to beat" : ", locked"}`;
  return <li className={`tw-row is-${state} ${number % 2 ? "is-left" : "is-right"}`} aria-current={state === "open" ? "step" : undefined}>
    <button type="button" className={`tw-node is-${floor.difficulty} ${selected ? "is-selected" : ""}`} onClick={onSelect} aria-label={label} aria-pressed={selected}>
      <ArtPic kind="floor" k={number} className="tw-node-pic" alt="" fallback={fallback} />
      {state === "cleared" && <span className="tw-node-badge is-done"><Ico name="check" size={14} /></span>}
      {state === "locked" && <span className="tw-node-badge is-lock" aria-hidden="true">🔒</span>}
      {active && <span className="tw-node-badge is-live" aria-hidden="true">⚔</span>}
    </button>
    <span className="tw-label">
      {state === "open" && <small>NEXT CLIMB</small>}
      <strong>Floor {number}</strong>
      <em>{floor.name}</em>
    </span>
  </li>;
}

export function TowerScreen({ profile, tower, error, busy, onFight, onRetry, onBack, onHome, onNavigate, onLogout }) {
  const floors = tower?.floors || [];
  const built = useMemo(() => floors.filter((f) => f.built), [floors]);
  const topBuilt = built.length ? built[built.length - 1].number : 0;
  const soonFrom = topBuilt + 1;
  const [picked, setPicked] = useState(null);
  const focus = tower ? (tower.activeFloor || (tower.nextBuilt ? tower.nextFloor : topBuilt) || 1) : null;
  const shown = floors.find((f) => f.number === (picked ?? focus) && f.built) || built[0];
  const scene = useSceneStyle("tower");

  // Open the tower at the floor to beat.
  const list = useRef(null);
  useEffect(() => {
    list.current?.querySelector(".tw-row[aria-current], .tw-row:last-child")?.scrollIntoView({ block: "center" });
  }, [tower ? focus : null]);

  const inThisDuel = shown && tower?.activeFloor === shown.number;
  const action = !shown ? null
    : inThisDuel ? "Continue duel"
    : shown.state === "cleared" ? `Fight floor ${shown.number} again`
    : shown.state === "open" ? `Fight floor ${shown.number}` : "Locked";
  const blocked = Boolean(tower?.otherDuel) || (tower?.activeFloor && !inThisDuel);
  const blockedText = tower?.otherDuel ? "Finish or end your other duel first." : tower?.activeFloor && !inThisDuel ? `Your duel on floor ${tower.activeFloor} is still going.` : "";

  return <section className="home-world arena-world menu-world tower-world" aria-label="The Tower" style={scene}>
    <WorldTopbar profile={profile} onNavigate={onNavigate} onLogout={onLogout} title="The Tower" eyebrow="100 FLOORS" onBack={onBack} />
    <section className="arena-content tw-content">
      {error && <div className="message arena-notice" role="alert">{error} <button className="secondary" onClick={onRetry}>Try again</button></div>}
      {!tower && !error && <div className="message arena-notice" role="status">Loading the Tower…</div>}
      {tower && <div className="tw-page">
        <div className="tw-summary">
          <div><b>{tower.cleared}</b><span>Cleared</span></div>
          <div><b>{tower.highestCleared || "—"}</b><span>Highest floor</span></div>
          <div><b>{tower.built}/{tower.maxFloors}</b><span>Floors open</span></div>
        </div>

        <ol className="tw-tower" ref={list} aria-label="Floors, top floor first">
          {soonFrom <= tower.maxFloors && <li className="tw-soon">
            <span className="tw-soon-icon" aria-hidden="true"><Ico name="crown" size={22} /></span>
            <span><strong>Floors {soonFrom}{soonFrom < tower.maxFloors ? `–${tower.maxFloors}` : ""}</strong><em>Coming soon. New floors open as the Tower is built.</em></span>
          </li>}
          {[...built].reverse().map((f) => <FloorNode key={f.number} entry={f} selected={shown?.number === f.number} active={tower.activeFloor === f.number} onSelect={() => setPicked(f.number)} />)}
        </ol>

        {built.length === 0 && <p className="tw-empty">The Tower's first floor has not been built yet. Check back soon.</p>}

        {shown && <article className="tw-card" aria-live="polite">
          <div className="tw-card-head">
            <span className="tw-card-pic"><ArtPic kind="floor" k={shown.number} alt="" fallback={<ArtPic kind="shade" k={shown.floor.difficulty} alt="" fallback={<b>{shown.number}</b>} />} /></span>
            <span className="tw-card-title"><small>FLOOR {shown.number}</small><strong>{shown.floor.name}</strong></span>
            <span className={`tw-diff is-${shown.floor.difficulty}`}>{SHADE[shown.floor.difficulty] || "Shade"}</span>
          </div>
          {shown.floor.modifier && <p className="tw-rule">{shown.floor.modifier}</p>}
          <div className="tw-facts">
            <span>You start at <b>{shown.floor.startHp}</b>/{tower.maxHp} HP</span>
            {shown.floor.shadeShield > 0 && <span>Shade ward <b>{shown.floor.shadeShield}</b></span>}
            {shown.state === "cleared" && <span>Won <b>{shown.wins}</b> {shown.wins === 1 ? "time" : "times"}</span>}
          </div>
          <div className={`tw-reward ${shown.state === "cleared" ? "is-claimed" : ""}`}>
            <span>{shown.state === "cleared" ? "FIRST CLEAR · CLAIMED" : "FIRST CLEAR"}</span>
            {shown.state === "cleared"
              ? <span className="tw-claimed"><Ico name="check" size={16} /> Rewards collected. Retries pay XP only.</span>
              : <Rewards coins={shown.floor.rewardCoins} gems={shown.floor.rewardGems} materials={shown.floor.rewards} />}
          </div>
          {shown.state === "locked" && <p className="tw-note">Clear floor {shown.number - 1} to open this floor.</p>}
          {blocked && shown.state !== "locked" && <p className="tw-note">{blockedText}</p>}
          <button type="button" className="tw-go" onClick={() => onFight(shown.number)} disabled={busy || shown.state === "locked" || blocked}>{action}</button>
        </article>}
      </div>}
    </section>
    <WorldBottomNav active="arena" onHome={onHome} onNavigate={onNavigate} />
  </section>;
}
