// League table, match history, round lists and the result summary.

import { useEffect, useState } from "react";
import { WorldBottomNav, WorldTopbar } from "./world";
import { ArtPic } from "./art";
import { MasteryLevelUp } from "./mastery";
import { DuelHabits, ReplayButton } from "./replay";
import { Avatar, Ico } from "./ui";
import { openProfile } from "./api";
import { sfx } from "./sfx";
import "../ranks.css";

/* ---------- Ranks ---------- */
const RANK_TABS = [["ladder", "Ladder"], ["board", "Players"], ["history", "My duels"], ["fame", "Hall of Fame"]];

// Seasons are saved as "2026-11"; show them as "November 2026". Older names pass through unchanged.
export function seasonLabel(name) {
  const m = /^(\d{4})-(\d{2})$/.exec(name || "");
  if (!m) return name || "";
  return new Date(Date.UTC(+m[1], +m[2] - 1, 1)).toLocaleDateString(undefined, { month: "long", year: "numeric", timeZone: "UTC" });
}

function Crest({ league, name, size = "md" }) {
  return <span className={`rk-crest rk-crest-${size} ${league <= 3 ? "is-gold" : league <= 6 ? "is-silver" : "is-bronze"}`}>
    <ArtPic kind="league" k={league} className="crest-pic" alt={name} fallback={<b>{league}</b>} />
  </span>;
}

export function RankScreen({ initialTab = "ladder", league, content, profile, loadHistory, loadRounds, loadStats, onBack, onNavigate, onLogout }) {
  const [tab, setTab] = useState(initialTab);
  const leaders = league?.leaderboard || [];
  const myIndex = leaders.findIndex((item) => item.username === profile.username);
  const now = new Date();
  const wheelEnds = Date.UTC(now.getUTCFullYear(), now.getUTCMonth() + 1, 1);
  const daysLeft = Math.max(1, Math.ceil((wheelEnds - now.getTime()) / 864e5));
  const progress = Math.min(100, profile.points / profile.pointsPerLeague * 100);
  const tiers = (league?.leagues || []).slice().sort((a, b) => a.number - b.number);
  const nextTier = tiers.find((t) => t.number === profile.league - 1);
  const seasonTitle = content?.season ? `SEASON ${content.season.number} · ${content.season.title.toUpperCase()}` : "SEASON";
  const wins = profile.seasonWins ?? 0, played = profile.seasonMatches ?? 0;
  return <section className="home-world rank-world menu-world" aria-label="Ranks">
    <WorldTopbar profile={profile} onNavigate={onNavigate} onLogout={onLogout} title="Ranks" eyebrow={seasonTitle} onBack={onBack} />
    <section className="rank-content">
      <div className="rk-page">
        <div className="rk-hero">
          <div className="rk-hero-top">
            <Crest league={profile.league} name={profile.leagueName} size="lg" />
            <div className="rk-hero-copy">
              <small>Your league</small>
              <h2>{profile.leagueName}</h2>
              <span className="rk-hero-sub">League {profile.league} of {tiers.length || 10}{myIndex >= 0 ? <> · <b>#{myIndex + 1}</b> on the board</> : ""}</span>
            </div>
          </div>
          <div className="rk-bar"><i style={{ width: `${progress}%` }} /></div>
          <div className="rk-bar-text"><span><b>{profile.points}</b> / {profile.pointsPerLeague} points</span><span>{nextTier ? `${profile.pointsPerLeague - profile.points} to ${nextTier.name}` : "Top of the ladder"}</span></div>
          <div className="rk-stats">
            <div><strong>{wins}<small>W</small> {played - wins}<small>L</small></strong><span>This season</span></div>
            <div><strong>{played}</strong><span>Ranked duels</span></div>
            <div><strong>{daysLeft}<small>d</small></strong><span>Wheel turns</span></div>
          </div>
        </div>

        <div className="rk-tabs" role="tablist">
          {RANK_TABS.map(([key, label]) => <button key={key} type="button" role="tab" aria-selected={tab === key} className={tab === key ? "is-on" : ""} onClick={() => setTab(key)}>{label}</button>)}
        </div>

        {!league && tab !== "history" && <p className="rk-note">Loading ranks…</p>}
        {league && tab === "ladder" && <Ladder tiers={tiers} leaders={leaders} profile={profile} wheelSummary={content?.rules?.wheelSummary} />}
        {league && tab === "board" && <Board leaders={leaders} profile={profile} />}
        {tab === "history" && <><DuelHabits loadStats={loadStats} /><HistoryList loadHistory={loadHistory} loadRounds={loadRounds} /></>}
        {league && tab === "fame" && <HallOfFame league={league} leaders={leaders} profile={profile} minimum={league.minimumChampionMatches ?? content?.rules?.minimumChampionMatches ?? 30} daysLeft={daysLeft} />}
      </div>
    </section>
    <WorldBottomNav active="rankings" onNavigate={onNavigate} />
  </section>;
}

function Ladder({ tiers, leaders, profile, wheelSummary }) {
  const countIn = (n) => leaders.filter((item) => item.league === n).length;
  return <>
    <ol className="rk-ladder">
      {tiers.map((tier) => {
        const count = countIn(tier.number);
        const me = tier.number === profile.league;
        return <li key={tier.number} className={`rk-tier ${me ? "is-me" : ""} ${tier.number <= 3 ? "is-crown" : ""}`}>
          <Crest league={tier.number} name={tier.name} />
          <div className="rk-tier-copy"><strong>{tier.name}</strong><span>League {tier.number}{tier.number <= 3 ? " · crown league" : ""}</span></div>
          {me ? <span className="rk-you">You</span> : <span className="rk-count">{count ? `${count} mage${count === 1 ? "" : "s"}` : "—"}</span>}
        </li>;
      })}
    </ol>
    {wheelSummary && <p className="rk-note">{wheelSummary}</p>}
  </>;
}

function Board({ leaders, profile }) {
  if (!leaders.length) return <p className="rk-note">No ranked mages yet. Win a ranked duel to be the first.</p>;
  const podium = leaders.slice(0, 3);
  const order = podium.length === 3 ? [podium[1], podium[0], podium[2]] : podium;
  return <>
    <div className="rk-podium">
      {order.map((item) => {
        const place = leaders.indexOf(item) + 1;
        return <button type="button" key={item.username} className={`rk-podium-spot place-${place} ${item.username === profile.username ? "is-me" : ""}`} onClick={() => openProfile(item.username)}>
          {place === 1 && <span className="rk-podium-crown"><Ico name="crown" size={18} /></span>}
          <Avatar url={item.avatarUrl} name={item.username} size={place === 1 ? 58 : 46} className="rk-podium-avatar" />
          <strong>{item.username}</strong>
          <span>{item.leagueName}</span>
          <em>{item.points} pts</em>
          <i className="rk-podium-step">{place}</i>
        </button>;
      })}
    </div>
    <div className="rk-board">
      {leaders.slice(3).map((item, i) => <button type="button" key={item.username} className={`rk-row ${item.username === profile.username ? "is-me" : ""}`} onClick={() => openProfile(item.username)}>
        <span className="rk-row-num">{i + 4}</span>
        <Avatar url={item.avatarUrl} name={item.username} size={36} className="rk-row-avatar" />
        <span className="rk-row-who"><strong>{item.username}</strong><small>{item.className || "Unbound mage"}</small></span>
        <span className="rk-row-league"><Crest league={item.league} name={item.leagueName} size="sm" /><span><b>{item.points}</b> pts</span></span>
      </button>)}
    </div>
    <p className="rk-note">Ordered by league, then points. Tap a mage to see their profile.</p>
  </>;
}

function HallOfFame({ league, leaders, profile, minimum, daysLeft }) {
  const hall = league.hallOfFame || [];
  const [latest, ...older] = hall;
  // The board is in the same order the Wheel uses, so the first eligible mage is who would be crowned today.
  const leader = leaders.find((item) => item.seasonMatches >= minimum);
  const played = profile.seasonMatches ?? 0;
  const eligible = played >= minimum;
  return <>
    <div className="rk-race">
      <div className="rk-race-head"><small>This season's crown</small><span>{daysLeft} day{daysLeft === 1 ? "" : "s"} left</span></div>
      {leader
        ? <button type="button" className="rk-race-leader" onClick={() => openProfile(leader.username)}>
            <Avatar url={leader.avatarUrl} name={leader.username} size={40} />
            <span><strong>{leader.username === profile.username ? "You lead the race" : `${leader.username} leads`}</strong><small>{leader.leagueName} · {leader.points} pts · {leader.seasonMatches} ranked duels</small></span>
            <Ico name="crown" size={22} />
          </button>
        : <p className="rk-race-empty">No one has played {minimum} ranked duels yet. The crown is open.</p>}
      <div className="rk-race-me">
        <div className="rk-bar-text"><span>{eligible ? "You can be crowned" : "Your ranked duels"}</span><span><b>{Math.min(played, minimum)}</b> / {minimum}</span></div>
        <div className={`rk-bar ${eligible ? "is-full" : ""}`}><i style={{ width: `${Math.min(100, played / minimum * 100)}%` }} /></div>
      </div>
      <p className="rk-race-rule">On the 1st of each month the highest mage with at least {minimum} ranked duels that season is crowned and joins the Hall forever.</p>
    </div>

    <h3 className="rk-section">Past champions</h3>
    {!latest && <div className="rk-empty"><Ico name="crown" size={40} /><strong>The first crown is waiting</strong><span>Finish a season at the top with {minimum} ranked duels to be the first name here.</span></div>}
    {latest && <button type="button" className="rk-champion" onClick={() => openProfile(latest.username)}>
      <span className="rk-champion-crown"><Ico name="crown" size={22} /></span>
      <Avatar url={latest.avatarUrl} name={latest.username} size={64} className="rk-champion-avatar" />
      <small>{seasonLabel(latest.seasonName)} champion</small>
      <strong>{latest.username}</strong>
      <span>{[latest.className, latest.leagueName || `League ${latest.league}`, `${latest.matches} duels`].filter(Boolean).join(" · ")}</span>
    </button>}
    {older.length > 0 && <div className="rk-board">
      {older.map((item) => <button type="button" key={item.id || `${item.seasonName}-${item.username}`} className="rk-row" onClick={() => openProfile(item.username)}>
        <span className="rk-row-num"><Ico name="crown" size={16} /></span>
        <Avatar url={item.avatarUrl} name={item.username} size={36} className="rk-row-avatar" />
        <span className="rk-row-who"><strong>{item.username}</strong><small>{item.className || "Mage"} · {item.matches} duels</small></span>
        <span className="rk-row-season">{seasonLabel(item.seasonName)}</span>
      </button>)}
    </div>}
  </>;
}

/* ---------- Results, history and the tutorial ---------- */
export const signed = (n) => (n > 0 ? `+${n}` : `${n}`);

export function RoundsList({ rounds }) {
  if (!rounds) return <p className="muted">Loading rounds…</p>;
  if (!rounds.length) return <p className="muted">No rounds were recorded for this duel.</p>;
  const side = (s) => <span className="round-side"><b className="round-rune">{s.symbol}</b>{s.rune} · {s.form} <em className={`state-tag type-${s.state.toLowerCase()}`}>{s.state}</em>{s.committed && <i className="round-commit" title="Form matched state">★</i>}</span>;
  return <ol className="rounds-list">
    {rounds.map((round) => <li key={round.turn} className={`round-row clash-${round.clash}`}>
      <span className="round-turn">T{round.turn}</span>
      {side(round.me)}
      <span className="round-clash">{round.clash === "won" ? "Won clash" : round.clash === "lost" ? "Lost clash" : "Even"}</span>
      {side(round.them)}
      <span className="round-hp">{round.myHp} – {round.opponentHp}</span>
    </li>)}
  </ol>;
}

// A reward number that counts up from zero when the result appears, with a coin tick as it lands.
function CountUp({ value, prefix = "+", suffix = "", sound, delay = 0 }) {
  const [shown, setShown] = useState(0);
  useEffect(() => {
    if (!value) { setShown(value || 0); return undefined; }
    let frame = 0;
    let start = 0;
    const duration = Math.min(1200, 400 + Math.abs(value) * 6);
    const step = (t) => {
      if (!start) start = t;
      const p = Math.min(1, (t - start) / duration);
      setShown(Math.round(value * (1 - Math.pow(1 - p, 3))));
      if (p < 1) frame = requestAnimationFrame(step);
      else if (sound) sound();
    };
    const id = setTimeout(() => { frame = requestAnimationFrame(step); }, delay);
    return () => { clearTimeout(id); cancelAnimationFrame(frame); };
  }, [value]);
  return <span className="count-up">{prefix}{shown}{suffix}</span>;
}

export function ResultSummary({ combat, onLoadRounds }) {
  const [rounds, setRounds] = useState(null);
  const [open, setOpen] = useState(false);
  const result = combat.result;
  async function toggle() {
    const next = !open;
    setOpen(next);
    if (next && !rounds) {
      const detail = await onLoadRounds?.(combat.matchId);
      setRounds(detail?.rounds || []);
    }
  }
  return <div className="result-summary">
    {result && !combat.practice && <dl className="result-rows">
      {(!combat.mode || combat.mode === "ranked") && <>
        <div><dt>League points</dt><dd className={result.pointsDelta >= 0 ? "is-up" : "is-down"}>{signed(result.pointsDelta)}</dd></div>
        <div><dt>Skill rating</dt><dd className={result.ratingDelta >= 0 ? "is-up" : "is-down"}>{signed(result.ratingDelta)}</dd></div>
      </>}
      {combat.mode !== "friend" && <div><dt>Coins</dt><dd className="is-up is-counting"><CountUp value={result.coins} sound={sfx.coin} delay={500} /></dd></div>}
      <div><dt>Experience</dt><dd className="is-xp is-counting"><CountUp value={result.xp ?? 0} suffix=" XP" delay={800} /></dd></div>
      {result.masteryXp > 0 && <div><dt>Mastery</dt><dd className="is-xp">+{result.masteryXp} {combat.myClass} XP</dd></div>}
      {result.drops?.length > 0 && <div><dt>Materials</dt><dd className="is-forge result-drops">{result.drops.map((d) => <span key={d.key} className={`drop-chip rarity-${d.rarity}`} title={d.name}><i><ArtPic kind="material" k={d.key} fallback={d.icon} /></i>{d.name} ×{d.count}</span>)}</dd></div>}
      <div><dt>Turns</dt><dd>{result.turns}</dd></div>
    </dl>}
    {result && combat.practice && (result.xp > 0 || result.coins > 0) && <dl className="result-rows">{result.coins > 0 && <div><dt>Coins</dt><dd className="is-up is-counting"><CountUp value={result.coins} sound={sfx.coin} delay={500} /></dd></div>}<div><dt>Experience</dt><dd className="is-xp is-counting"><CountUp value={result.xp} suffix=" XP" delay={800} /></dd></div>{result.drops?.length > 0 && <div><dt>Materials</dt><dd className="is-forge result-drops">{result.drops.map((d) => <span key={d.key} className={`drop-chip rarity-${d.rarity}`} title={d.name}><i><ArtPic kind="material" k={d.key} fallback={d.icon} /></i>{d.name} ×{d.count}</span>)}</dd></div>}</dl>}
    {result?.levelUp && <p className="result-levelup"><b>Level {result.levelUp.level}!</b> +{result.levelUp.coins} coins{result.levelUp.gems ? ` · +${result.levelUp.gems} gems` : ""}</p>}
    <MasteryLevelUp levelUp={result?.masteryLevelUp} />
    {result?.leagueChange > 0 && <p className="result-promo">Promoted! You climbed {result.leagueChange} league{result.leagueChange > 1 ? "s" : ""}.</p>}
    {result?.leagueChange < 0 && <p className="result-demo">You dropped a league. Win your way back.</p>}
    <div className="result-actions">
      <button type="button" className="secondary result-rounds-toggle" onClick={toggle} aria-expanded={open}>{open ? "Hide rounds" : "Round by round"}</button>
      {onLoadRounds && <ReplayButton matchId={combat.matchId} loadReplay={(id) => onLoadRounds(id, "replay")} className="secondary result-rounds-toggle" />}
    </div>
    {open && <RoundsList rounds={rounds} />}
  </div>;
}

export function HistoryList({ loadHistory, loadRounds }) {
  const [items, setItems] = useState(null);
  const [openId, setOpenId] = useState(null);
  const [rounds, setRounds] = useState({});
  useEffect(() => { loadHistory().then((list) => setItems(list || [])).catch(() => setItems([])); }, []);
  async function toggle(id) {
    setOpenId(openId === id ? null : id);
    if (!rounds[id]) {
      const detail = await loadRounds(id);
      setRounds((current) => ({ ...current, [id]: detail?.rounds || [] }));
    }
  }
  if (!items) return <p className="muted">Loading your duels…</p>;
  if (!items.length) return <p className="muted">No finished duels yet. Your matches will show up here.</p>;
  return <div className="history-list">
    {items.map((item) => <article key={item.matchId} className={`history-row is-${item.result}`}>
      <button type="button" className="history-head" onClick={() => toggle(item.matchId)} aria-expanded={openId === item.matchId}>
        <span className={`history-result is-${item.result}`}>{item.result === "win" ? "Victory" : item.result === "loss" ? "Defeat" : "Draw"}</span>
        <span className="history-vs"><strong>vs {item.opponent}</strong><small>{item.myClass} vs {item.opponentClass}{item.practice ? " · practice" : item.mode && item.mode !== "ranked" ? ` · ${item.mode}` : ""} · {item.turns} turns</small></span>
        {item.practice || item.mode === "friend" ? <span className="history-delta muted">{item.xp ? <b className="is-xp">+{item.xp} XP</b> : null}<small>No points</small></span> : item.mode === "casual" || item.mode === "draft" ? <span className="history-delta"><b className="is-up">+{item.coins} coins</b><small>{item.mode === "draft" ? "Draft" : "Casual"} · no points · +{item.xp ?? 0} XP</small></span> : <span className="history-delta"><b className={item.pointsDelta >= 0 ? "is-up" : "is-down"}>{signed(item.pointsDelta)} pts</b><small>{signed(item.ratingDelta)} rating · +{item.coins} coins · +{item.xp ?? 0} XP</small></span>}
        <time className="history-time">{new Date(String(item.completedAtUtc).endsWith("Z") ? item.completedAtUtc : `${item.completedAtUtc}Z`).toLocaleDateString()}</time>
      </button>
      {openId === item.matchId && <>
        <RoundsList rounds={rounds[item.matchId]} />
        <div className="history-replay"><ReplayButton matchId={item.matchId} loadReplay={(id) => loadRounds(id, "replay")} /></div>
      </>}
    </article>)}
  </div>;
}
