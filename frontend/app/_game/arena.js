// Choosing a mode, searching for a duel, and the match-found prompt.

import { useEffect, useRef, useState } from "react";
import { FriendChallengeActions } from "./friends";
import { Ico, formatClock } from "./ui";
import { ArtPic, useSceneStyle } from "./art";
import { DuelBanner, WorldBottomNav, WorldTopbar } from "./world";

// "3d 4h" until the Weekly Rune Trial rotates, ticking once a minute.
export function TrialCountdown({ rotatesAtUtc }) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 60000);
    return () => clearInterval(timer);
  }, []);
  const left = Math.max(0, Math.floor((new Date(rotatesAtUtc).getTime() - now) / 60000));
  const days = Math.floor(left / 1440), hours = Math.floor(left % 1440 / 60), minutes = left % 60;
  const text = days > 0 ? `${days}d ${hours}h` : hours > 0 ? `${hours}h ${minutes}m` : `${minutes}m`;
  return <span className="trial-countdown">New trial in {text}</span>;
}

// Which queue each Arena card's button joins, and its label.

// The button each queue mode shows on its Arena card.
const QUEUE_BUTTONS = {
  ranked: { mode: "ranked", label: "Find opponent", className: "arena-find" },
  casual: { mode: "casual", label: "Find casual", className: "arena-find is-casual secondary" },
  draft: { mode: "draft", label: "Find draft", className: "arena-find is-casual secondary" },
  trial: { mode: "trial", label: "Enter trial", className: "arena-find is-trial" }
};

export function ArenaScreen({ profile, content, contentError, onRetryContent, onShade, onGauntlet, duel, onContinue, onForfeit, notice, onBack, onFind, challenge, onCreateChallenge, onCancelChallenge, onJoinChallenge, onNavigate, onLogout }) {
  const scene = useSceneStyle("arena");
  const progress = Math.min(100, profile.points / profile.pointsPerLeague * 100);
  const modes = content?.arenaModes || [];
  const protectedMatches = content?.rules?.protectedBracketMatches ?? 20;
  return <section className="home-world arena-world menu-world" aria-label="The Arena" style={scene}>
    <WorldTopbar profile={profile} onNavigate={onNavigate} onLogout={onLogout} title="Arena" eyebrow="CHOOSE YOUR DUEL" onBack={onBack} />
    <section className="arena-content">
      <div className="arena-head">
        <div><span className="eyebrow">THE ARENA</span><h2>Choose your duel</h2></div>
        <div className="arena-head-actions"><button className="secondary" onClick={() => onNavigate("codex")}>Codex</button><button className="secondary" onClick={onBack}>Back to home</button></div>
      </div>
      {notice && <div className="message arena-notice" role="status">{notice}</div>}
      <DuelBanner duel={duel} onContinue={onContinue} onForfeit={onForfeit} />
      {!content && <div className="message arena-notice" role="alert">{contentError || "Loading duels from the server…"} {contentError && <button className="secondary" onClick={onRetryContent}>Try again</button>}</div>}
      <div className="arena-grid">
        <div className="arena-modes">
          {modes.map((mode) => <article className={`arena-mode ${mode.live ? "is-live" : "is-locked"}`} key={mode.key}>
            <span className="arena-mode-icon"><ArtPic kind="mode" k={mode.key} className="mode-pic" fallback={<Ico name={mode.icon} size={mode.live ? 54 : 38} />} /></span>
            <div className="arena-mode-copy"><h3>{mode.title}</h3><span className="arena-tag">{mode.tag}</span><p>{mode.description}</p>
              {mode.key === "trial" && content?.trial && <p className="trial-card-rule"><b>{content.trial.name}</b> · {content.trial.rule} <TrialCountdown rotatesAtUtc={content.trial.rotatesAtUtc} /></p>}</div>
            {!mode.live
              ? <button className="secondary" disabled>Locked</button>
              : mode.key === "gauntlet"
                ? <button className="arena-find" onClick={onGauntlet}>Enter the Gauntlet</button>
              : mode.key === "shade"
                ? <div className="arena-shade-actions"><button className="secondary" onClick={() => onShade("tutorial")} disabled={Boolean(duel)} title="A guided first duel">Tutorial</button><button className="secondary" onClick={() => onShade("easy")} disabled={Boolean(duel)}>Easy</button><button onClick={() => onShade("hard")} disabled={Boolean(duel)}>Hard</button></div>
                : mode.key === "friend"
                  ? <FriendChallengeActions challenge={challenge} busy={Boolean(duel)} onCreate={onCreateChallenge} onCancel={onCancelChallenge} onJoin={onJoinChallenge} />
                  : (() => {
                    const queue = QUEUE_BUTTONS[mode.key] || QUEUE_BUTTONS.ranked;
                    return <button className={queue.className} onClick={() => onFind(queue.mode)} disabled={Boolean(duel)} title={duel ? "Finish or end your current duel first" : undefined}>{queue.label}</button>;
                  })()}
          </article>)}
        </div>
        <aside className="arena-standing" aria-label="Your standing">
          <span className="eyebrow">YOUR STANDING</span>
          <strong className="standing-league">{profile.leagueName}</strong>
          <span className="standing-sub">League {profile.league} · {profile.className}</span>
          <div className="standing-bar" role="progressbar" aria-valuemin={0} aria-valuemax={profile.pointsPerLeague} aria-valuenow={profile.points}><i style={{ width: `${progress}%` }} /></div>
          <span className="standing-points">{profile.points} / {profile.pointsPerLeague} points to promotion</span>
          <dl className="standing-stats">
            <div><dt>Season matches</dt><dd>{profile.seasonMatches}</dd></div>
            <div><dt>Season wins</dt><dd>{profile.seasonWins ?? "—"}</dd></div>
          </dl>
          {profile.seasonMatches < protectedMatches && <p className="standing-note">New mage protection: your first {protectedMatches} matches are matched against other new players where possible.</p>}
        </aside>
      </div>
    </section>
    <WorldBottomNav active="arena" onHome={onBack} onNavigate={onNavigate} />
  </section>;
}

export function SearchScreen({ match, tips, onCancel, onShade, profile, onNavigate, onLogout }) {
  const [elapsed, setElapsed] = useState(0);
  const [tip, setTip] = useState(0);
  useEffect(() => {
    const started = Date.now();
    const timer = setInterval(() => setElapsed(Math.floor((Date.now() - started) / 1000)), 500);
    return () => clearInterval(timer);
  }, []);
  useEffect(() => {
    const timer = setInterval(() => setTip((value) => value + 1), 5000);
    return () => clearInterval(timer);
  }, []);
  const found = match.status === "found";
  const trial = match.mode === "trial";
  // Draft and Trials have no league stakes either, so they wait like casual before offering the Shade.
  const casual = match.mode === "casual" || match.mode === "draft" || trial;
  const modeLabel = trial ? "RUNE TRIAL" : match.mode === "draft" ? "DRAFT" : casual ? "CASUAL" : "RANKED";
  // Offer a practice duel when the wait gets long: sooner in casual, later in ranked where a fair match is worth waiting for.
  const others = typeof match.othersSearching === "number" ? match.othersSearching : null;
  const offerShade = !found && elapsed >= (casual ? 20 : 45) && Boolean(onShade);
  const quiet = others === 0 ? "No one else is searching right now." : others ? `${others} other ${others === 1 ? "mage is" : "mages are"} searching, but none close to your rank yet.` : "The search is taking a while.";
  return <section className="search-screen menu-world" aria-live="polite">
    {profile && <WorldTopbar profile={profile} onNavigate={onNavigate} onLogout={onLogout} title="Finding a duel" eyebrow={modeLabel} onBack={onCancel} />}
    <div className="search-card">
      <span className="eyebrow">{trial ? "RUNE TRIAL · NO POINTS" : casual ? `${modeLabel} DUEL · NO POINTS` : "RANKED DUEL"}</span>
      <h2>{found ? "Opponent found" : "Searching for a worthy opponent"}</h2>
      <div className="search-sigil" aria-hidden="true">
        <i className="ring ring-a" /><i className="ring ring-b" /><i className="ring ring-c" />
        {["ᚲ", "ᛁ", "ᛈ", "ᛇ"].map((glyph, index) => <b key={glyph} style={{ "--i": index }}>{glyph}</b>)}
        <span>ᚱ</span>
      </div>
      <div className="search-clock">{formatClock(elapsed)}</div>
      <p className="search-sub">{elapsed < 15 ? "Looking for mages of similar rank…" : elapsed < 45 ? "Widening the search for a fair match…" : "Still searching. Quiet realm tonight, but the search continues."}{others !== null && !found && <span className="search-count"> {others === 0 ? "No one else searching" : `${others} other${others === 1 ? "" : "s"} searching`}</span>}</p>
      {tips.length > 0 && !offerShade && <p className="search-tip"><b>Tip</b> {tips[tip % tips.length]}</p>}
      {offerShade && <div className="search-shade">
        <p><b>{quiet}</b> Leave the queue and duel the Shade, a computer opponent, instead. Practice only: no coins or points.</p>
        <div className="actions"><button onClick={() => onShade("easy")}>Fight the Shade</button><button className="secondary" onClick={() => onShade("hard")}>Hard Shade</button></div>
      </div>}
      <button className="secondary" onClick={onCancel}>Cancel search</button>
    </div>
  </section>;
}

export function MatchFoundOverlay({ match, error, onAccept, onDecline }) {
  const windowSeconds = match.acceptWindowSeconds || 10;
  const deadline = useRef(Date.now() + (match.secondsLeft ?? windowSeconds) * 1000);
  const [left, setLeft] = useState(match.secondsLeft ?? windowSeconds);
  const [pending, setPending] = useState(false);
  useEffect(() => { deadline.current = Date.now() + (match.secondsLeft ?? windowSeconds) * 1000; }, [match.secondsLeft, windowSeconds]);
  useEffect(() => {
    const timer = setInterval(() => setLeft(Math.max(0, Math.ceil((deadline.current - Date.now()) / 1000))), 200);
    return () => clearInterval(timer);
  }, []);
  const accepted = Boolean(match.accepted);
  async function press() {
    if (accepted || pending || left <= 0) return;
    setPending(true);
    await onAccept();
    setPending(false);
  }
  const fraction = Math.min(1, left / windowSeconds);
  return <div className="modal-scrim found-scrim" role="alertdialog" aria-modal="true" aria-labelledby="found-title">
    <section className={`found-card ${accepted ? "is-accepted" : ""} ${left <= 2 && !accepted ? "is-urgent" : ""}`}>
      <span className="eyebrow">THE ARENA CALLS</span>
      <h2 id="found-title">Match found!</h2>
      <div className="found-timer" aria-label={`${left} seconds left`}>
        <svg viewBox="0 0 120 120" aria-hidden="true"><circle className="found-track" cx="60" cy="60" r="52" /><circle className="found-progress" cx="60" cy="60" r="52" style={{ strokeDasharray: 326.7, strokeDashoffset: 326.7 * (1 - fraction) }} /></svg>
        <strong>{accepted ? "✓" : left}</strong>
      </div>
      {accepted
        ? <p className="found-wait">You are ready. Waiting for your opponent<span className="dots" aria-hidden="true"><i /><i /><i /></span></p>
        : <button className="found-enter" onClick={press} disabled={left <= 0 || pending}>{left <= 0 ? "Too late…" : "Enter match"}</button>}
      <p className="found-sub">{accepted ? "The duel begins as soon as both mages are in." : "Both mages must enter before the timer ends."}</p>
      {error && <p className="found-error" role="alert">{error}</p>}
      <button className="secondary found-cancel" onClick={onDecline}>{accepted ? "Cancel and leave" : "Decline match"}</button>
    </section>
  </div>;
}
