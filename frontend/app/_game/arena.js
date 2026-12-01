// Choosing a mode, searching for a duel, and the match-found prompt.

import { useEffect, useRef, useState } from "react";
import { FriendChallengeActions } from "./friends";
import { Ico, formatClock } from "./ui";
import { ArtPic, useArtUrl, useSceneStyle } from "./art";
import "../battle.css";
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

// The queue each mode's button joins.
const QUEUE = { ranked: "ranked", casual: "casual", draft: "draft", trial: "trial" };
// Modes that sit under "Against the Shades" instead of the PvP list.
const SHADE_MODES = new Set(["tower", "shade"]);

// Choose your battle: Ranked as the big card, the other duels as tiles, the Weekly Trial as a strip,
// then the Shade modes, then duelling a friend. Every mode comes from the server (the admin can edit them).
export function ArenaScreen({ profile, content, contentError, onRetryContent, onShade, onTower, duel, onContinue, onForfeit, notice, onBack, onFind, challenge, onCreateChallenge, onCancelChallenge, onJoinChallenge, onNavigate, onLogout }) {
  const scene = useSceneStyle("arena");
  const modes = content?.arenaModes || [];
  const protectedMatches = content?.rules?.protectedBracketMatches ?? 20;
  const busy = Boolean(duel);
  const busyTitle = busy ? "Finish or end your current duel first" : undefined;
  const ranked = modes.find((m) => m.key === "ranked");
  const trial = modes.find((m) => m.key === "trial");
  const friend = modes.find((m) => m.key === "friend");
  const pvp = modes.filter((m) => m !== ranked && m !== trial && m !== friend && !SHADE_MODES.has(m.key));
  const shades = modes.filter((m) => SHADE_MODES.has(m.key));
  const find = (mode) => onFind(QUEUE[mode.key] || "ranked");
  return <section className="home-world arena-world menu-world battle-world" aria-label="Choose your battle" style={scene}>
    <WorldTopbar profile={profile} onNavigate={onNavigate} onLogout={onLogout} title="Battle" eyebrow="CHOOSE YOUR" onBack={onBack} />
    <section className="arena-content">
      <div className="bt-page">
        {notice && <div className="message arena-notice" role="status">{notice}</div>}
        <DuelBanner duel={duel} onContinue={onContinue} onForfeit={onForfeit} />
        {!content && <div className="message arena-notice" role="alert">{contentError || "Loading duels from the server…"} {contentError && <button className="secondary" onClick={onRetryContent}>Try again</button>}</div>}

        {ranked && <RankedCard mode={ranked} profile={profile} busy={busy} busyTitle={busyTitle} onFind={() => find(ranked)} />}

        {pvp.length > 0 && <h2 className="bt-section">More duels</h2>}
        {pvp.length > 0 && <div className="bt-tiles">
          {pvp.map((mode) => <ModeTile key={mode.key} mode={mode} disabled={!mode.live || busy} title={!mode.live ? "Locked" : busyTitle} onClick={() => find(mode)} />)}
        </div>}

        {trial && <button type="button" className="bt-trial" onClick={() => find(trial)} disabled={!trial.live || busy} title={!trial.live ? "Locked" : busyTitle}>
          <span className="bt-trial-icon"><ArtPic kind="mode" k="trial" className="mode-pic" fallback={<Ico name={trial.icon || "rune"} size={26} />} /></span>
          <span className="bt-trial-copy"><small>WEEKLY TRIAL</small><strong>{content?.trial?.name || trial.title}</strong>{content?.trial?.rule && <em>{content.trial.rule}</em>}</span>
          {content?.trial?.rotatesAtUtc && <TrialCountdown rotatesAtUtc={content.trial.rotatesAtUtc} />}
        </button>}

        {shades.length > 0 && <>
          <h2 className="bt-section">Against the Shades</h2>
          <div className="bt-tiles">
            {shades.map((mode) => mode.key === "tower"
              ? <ModeTile key={mode.key} mode={mode} tall disabled={!mode.live} title={!mode.live ? "Locked" : undefined} onClick={onTower} />
              : <div key={mode.key} className={`bt-tile is-tall is-shade ${mode.live ? "" : "is-locked"}`}>
                  <ModeArt mode={mode} />
                  <span className="bt-tile-copy"><strong>{mode.title}</strong><small>{mode.tag}</small></span>
                  <span className="bt-shade-picks">
                    <button type="button" onClick={() => onShade("tutorial")} disabled={!mode.live || busy} title="A guided first duel">Tutorial</button>
                    <button type="button" onClick={() => onShade("easy")} disabled={!mode.live || busy}>Easy</button>
                    <button type="button" onClick={() => onShade("hard")} disabled={!mode.live || busy}>Hard</button>
                  </span>
                </div>)}
          </div>
        </>}

        {friend && <div className={`bt-friend ${friend.live ? "" : "is-locked"}`}>
          <span className="bt-friend-head"><Ico name="friends" size={24} /><strong>{friend.title}</strong></span>
          {friend.live
            ? <FriendChallengeActions challenge={challenge} busy={busy} onCreate={onCreateChallenge} onCancel={onCancelChallenge} onJoin={onJoinChallenge} />
            : <small>Locked</small>}
        </div>}

        {profile.seasonMatches < protectedMatches && <p className="bt-note">New mage protection: your first {protectedMatches} ranked matches are against other new players where possible.</p>}
        <button type="button" className="bt-link" onClick={() => onNavigate("codex")}><Ico name="book" size={18} />How duels work (Codex)</button>
      </div>
    </section>
    <WorldBottomNav active="arena" onHome={onBack} onNavigate={onNavigate} />
  </section>;
}

// The uploaded picture for a mode, or its icon.
function ModeArt({ mode }) {
  return <span className="bt-tile-icon"><ArtPic kind="mode" k={mode.key} className="mode-pic" fallback={<Ico name={mode.icon || "swords"} size={30} />} /></span>;
}

function ModeTile({ mode, tall, disabled, title, onClick }) {
  const art = useArtUrl("mode", mode.key);
  return <button type="button" className={`bt-tile ${tall ? "is-tall" : ""} ${art ? "has-art" : ""} ${mode.live ? "" : "is-locked"}`} onClick={onClick} disabled={disabled} title={title}
    style={art ? { "--tile-art": `url("${art}")` } : undefined}>
    {!art && <ModeArt mode={mode} />}
    <span className="bt-tile-copy"><strong>{mode.title}</strong><small>{mode.live ? mode.tag : "Locked"}</small></span>
  </button>;
}

function RankedCard({ mode, profile, busy, busyTitle, onFind }) {
  const art = useArtUrl("mode", "ranked");
  const crest = useArtUrl("league", profile.league);
  const progress = Math.min(100, profile.points / Math.max(1, profile.pointsPerLeague) * 100);
  return <article className={`bt-ranked ${art ? "has-art" : ""}`} style={art ? { "--tile-art": `url("${art}")` } : undefined} aria-label={mode.title}>
    {!art && <span className="bt-ranked-glyph" aria-hidden="true"><Ico name={mode.icon || "swords"} size={120} /></span>}
    <div className="bt-ranked-copy">
      <small>{mode.tag}</small>
      <h2>{mode.title}</h2>
      <span className="bt-league">
        {crest ? <img src={crest} alt="" /> : <Ico name="crown" size={22} />}
        <b>{profile.leagueName}</b> · {profile.points}/{profile.pointsPerLeague}
      </span>
      <span className="bt-bar" role="progressbar" aria-label="Points to promotion" aria-valuemin={0} aria-valuemax={profile.pointsPerLeague} aria-valuenow={profile.points}><i style={{ width: `${progress}%` }} /></span>
      <button type="button" className="bt-go" onClick={onFind} disabled={!mode.live || busy} title={!mode.live ? "Locked" : busyTitle}>{mode.live ? "Find match" : "Locked"}</button>
    </div>
  </article>;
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
