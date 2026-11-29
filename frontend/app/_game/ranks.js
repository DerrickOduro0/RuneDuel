// League table, match history, round lists and the result summary.

import { useEffect, useState } from "react";
import { WorldBottomNav, WorldTopbar } from "./world";
import { ArtPic } from "./art";
import { MasteryLevelUp } from "./mastery";
import { DuelHabits, ReplayButton } from "./replay";

/* ---------- Ranks ---------- */
export function RankScreen({ league, content, profile, loadHistory, loadRounds, loadStats, onBack, onNavigate, onLogout }) {
  const [tab, setTab] = useState("ladder");
  const leaders = league?.leaderboard || [];
  const myIndex = leaders.findIndex((item) => item.username === profile.username);
  const now = new Date();
  const wheelEnds = Date.UTC(now.getUTCFullYear(), now.getUTCMonth() + 1, 1);
  const daysLeft = Math.max(1, Math.ceil((wheelEnds - now.getTime()) / 864e5));
  const progress = Math.min(100, profile.points / profile.pointsPerLeague * 100);
  const tiers = (league?.leagues || []).slice().sort((a, b) => a.number - b.number);
  const tierClass = (n) => (n <= 3 ? "tier-gold" : n <= 6 ? "tier-silver" : "tier-bronze");
  const countIn = (n) => leaders.filter((item) => item.league === n).length;
  return <section className="home-world rank-world menu-world" aria-label="Ranks">
    <WorldTopbar profile={profile} onNavigate={onNavigate} onLogout={onLogout} title="Ranks" eyebrow={content?.season ? `SEASON ${content.season.number} · ${content.season.title.toUpperCase()}` : "SEASON"} onBack={onBack} />
    <section className="rank-content">
      <div className="arena-head">
        <div><span className="eyebrow">{content?.season ? `SEASON ${content.season.number} · ${content.season.title.toUpperCase()}` : "SEASON"}</span><h2>Ranks</h2></div>
        <button className="secondary" onClick={onBack}>Back to home</button>
      </div>
      <div className="rank-summary">
        <div className={`rank-emblem ${tierClass(profile.league)}`}><ArtPic kind="league" k={profile.league} className="crest-pic" alt={profile.leagueName} fallback={<span>{profile.league}</span>} /></div>
        <div className="rank-summary-copy">
          <strong>{profile.leagueName}</strong>
          <span>League {profile.league} of {tiers.length || 10} · {myIndex >= 0 ? `Server rank #${myIndex + 1}` : "Unranked on the board yet"}</span>
          <div className="standing-bar"><i style={{ width: `${progress}%` }} /></div>
          <small>{profile.points} / {profile.pointsPerLeague} points · {profile.league > 1 ? `${profile.pointsPerLeague - profile.points} to ${tiers.find((t) => t.number === profile.league - 1)?.name || "promotion"}` : "You stand at the top"}</small>
        </div>
        <div className="rank-wheel"><span className="eyebrow">THE WHEEL TURNS IN</span><strong>{daysLeft}<small> day{daysLeft === 1 ? "" : "s"}</small></strong><span>{content?.rules?.wheelSummary}</span></div>
      </div>
      <div className="rank-tabs" role="tablist">
        {[["ladder", "Ladder"], ["board", "Leaderboard"], ["history", "My duels"], ["fame", "Hall of Fame"]].map(([key, label]) => <button key={key} role="tab" aria-selected={tab === key} className={tab === key ? "is-on" : ""} onClick={() => setTab(key)}>{label}</button>)}
      </div>
      {!league && <p className="muted">Loading ranks…</p>}
      {league && tab === "ladder" && <ol className="ladder">
        {tiers.map((tier) => <li key={tier.number} className={`ladder-row ${tierClass(tier.number)} ${tier.number === profile.league ? "is-me" : ""}`}>
          <span className="ladder-num"><ArtPic kind="league" k={tier.number} className="crest-pic" alt={tier.name} fallback={tier.number} /></span>
          <strong>{tier.name}</strong>
          <span className="ladder-count">{countIn(tier.number)} mage{countIn(tier.number) === 1 ? "" : "s"}</span>
          {tier.number === profile.league && <span className="ladder-you">YOU ARE HERE</span>}
        </li>)}
      </ol>}
      {league && tab === "board" && <div className="leaderboard">
        {leaders.length === 0 && <p className="muted">No ranked mages yet.</p>}
        {leaders.map((item, index) => <div className={`leader-row ${index < 3 ? "top-rank" : ""} ${item.username === profile.username ? "is-me" : ""}`} key={item.username}><span className={`rank-number rank-${index + 1}`}>{index + 1}</span><span className="leader-avatar">{item.username.slice(0, 1).toUpperCase()}</span><div className="leader-player"><strong>{item.username}</strong><span>{item.className || "Unbound mage"}</span></div><div className="leader-league"><strong>{item.leagueName}</strong><span>League {item.league}</span></div><strong className="leader-points">{item.points}<small> pts</small></strong></div>)}
      </div>}
      {tab === "history" && <><DuelHabits loadStats={loadStats} /><HistoryList loadHistory={loadHistory} loadRounds={loadRounds} /></>}
      {league && tab === "fame" && <div className="hall-card"><div className="hall-icon">✦</div><div><div className="eyebrow">HALL OF FAME</div><h3>Past champions</h3>{league.hallOfFame.length ? <ul>{league.hallOfFame.map((item) => <li key={`${item.seasonName}-${item.username}`}><strong>{item.username}</strong><span>{item.seasonName}</span></li>)}</ul> : <p className="muted">The first crown is waiting. Finish a season at #1 with at least {content?.rules?.minimumChampionMatches ?? 30} matches to claim it.</p>}</div></div>}
    </section>
    <WorldBottomNav active="" onHome={onBack} onNavigate={onNavigate} />
  </section>;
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
      {combat.mode !== "friend" && <div><dt>Coins</dt><dd className="is-up">+{result.coins}</dd></div>}
      <div><dt>Experience</dt><dd className="is-xp">+{result.xp ?? 0} XP</dd></div>
      {result.masteryXp > 0 && <div><dt>Mastery</dt><dd className="is-xp">+{result.masteryXp} {combat.myClass} XP</dd></div>}
      {result.drops?.length > 0 && <div><dt>Materials</dt><dd className="is-forge result-drops">{result.drops.map((d) => <span key={d.key} className={`drop-chip rarity-${d.rarity}`} title={d.name}><i><ArtPic kind="material" k={d.key} fallback={d.icon} /></i>{d.name} ×{d.count}</span>)}</dd></div>}
      <div><dt>Turns</dt><dd>{result.turns}</dd></div>
    </dl>}
    {result && combat.practice && (result.xp > 0 || result.coins > 0) && <dl className="result-rows">{result.coins > 0 && <div><dt>Coins</dt><dd className="is-up">+{result.coins}</dd></div>}<div><dt>Experience</dt><dd className="is-xp">+{result.xp} XP</dd></div>{result.drops?.length > 0 && <div><dt>Materials</dt><dd className="is-forge result-drops">{result.drops.map((d) => <span key={d.key} className={`drop-chip rarity-${d.rarity}`} title={d.name}><i><ArtPic kind="material" k={d.key} fallback={d.icon} /></i>{d.name} ×{d.count}</span>)}</dd></div>}</dl>}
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
