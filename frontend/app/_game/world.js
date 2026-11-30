// The frame around every screen: sign-in, class choice, top bar, navigation, home, settings, banners.

import { NotificationSettings } from "./pwa";
import { useEffect, useRef, useState } from "react";
import { openProfile, useFriendState } from "./api";
import { Avatar, ClassPortrait, GAME_SUBTITLE, GAME_TITLE, Ico } from "./ui";
import { ArtPic, useSceneStyle } from "./art";
import { PlaceIcon, WorldMap } from "./worldmap";
import { useArtUrl } from "./art";

export function Auth({ onSubmit, loading }) {
  const [registering, setRegistering] = useState(false);
  return (
    <section className="panel auth-panel">
      <div className="tabs">
        <button className={!registering ? "active" : ""} onClick={() => setRegistering(false)}>Log in</button>
        <button className={registering ? "active" : ""} onClick={() => setRegistering(true)}>Create account</button>
      </div>
      {registering ? (
        <form onSubmit={(event) => onSubmit(event, "register")}>
          <label>Username<input name="username" required /></label>
          <label>Email<input name="email" type="email" required /></label>
          <label>Password (8+ characters)<input name="password" type="password" minLength="8" required /></label>
          <button disabled={loading}>{loading ? "Creating…" : "Create account"}</button>
        </form>
      ) : (
        <form onSubmit={(event) => onSubmit(event, "login")}>
          <label>Username or email<input name="identifier" required /></label>
          <label>Password<input name="password" type="password" required /></label>
          <button disabled={loading}>{loading ? "Logging in…" : "Log in"}</button>
        </form>
      )}
    </section>
  );
}

export function ClassSelection({ classes, loading, onChoose }) {
  return <section className="panel class-panel"><div className="eyebrow">INITIATION RITE</div><h2>Choose your class</h2><p className="step-help">Your path begins here. Choose the magic that will define your legend.</p><p className="muted">This choice is permanent for the season.</p>{classes.length === 0 ? <p>Loading classes…</p> : <div className="cards">{classes.map((item) => <article className={`card class-card ${item.name.toLowerCase()}`} key={item.name}><ClassPortrait item={item} /><h3>{item.name}</h3><p className="class-playstyle">{item.playstyle}</p><p><strong>Core rule</strong><br />{item.coreRule}</p><ul>{item.runes.map((rune) => <li key={rune.name}><strong className="rune-symbol">{rune.symbol}</strong> <span>{rune.name} — {rune.meaning}</span></li>)}</ul><button disabled={loading} onClick={() => onChoose(item.name)}>{loading ? "Saving…" : `Choose ${item.name}`}</button></article>)}</div>}</section>;
}

// Shown anywhere in the game (except during a duel) when a friend sends a duel invite.
export function FriendInviteBanner({ onAnswer }) {
  const friends = useFriendState();
  const [busy, setBusy] = useState(false);
  const invite = friends.invites[0];
  if (!invite) return null;
  async function answer(accept) {
    setBusy(true);
    await onAnswer(invite, accept);
    setBusy(false);
  }
  return <div className="invite-banner" role="alert">
    <span className="invite-text"><b>{invite.from}</b> challenges you to a duel{friends.invites.length > 1 ? ` (+${friends.invites.length - 1} more)` : ""}</span>
    <span className="invite-actions"><button disabled={busy} onClick={() => answer(true)}>Join</button><button className="secondary" disabled={busy} onClick={() => answer(false)}>Decline</button></span>
  </div>;
}

// On the home screen the top bar shows the player card. On menu pages (title given) it becomes
// a slim full-width bar with a back button and the page title; the wallet is on every page.
export function WorldTopbar({ profile, onNavigate, onLogout, title, eyebrow, onBack }) {
  const level = profile.progress || { level: 1, xp: 0, xpToNext: 100 };
  const xpShare = level.maxLevel ? 100 : Math.min(100, (level.xp / Math.max(1, level.xpToNext)) * 100);
  return <header className={`world-topbar ${title ? "is-menu" : ""}`}>
    {title
      ? <div className="menu-head">
          {onBack && <button className="world-icon menu-back" onClick={onBack} aria-label="Back"><span aria-hidden="true">‹</span></button>}
          <div className="menu-title">{eyebrow && <span className="eyebrow">{eyebrow}</span>}<strong>{title}</strong></div>
        </div>
      : <button type="button" className="world-player" onClick={() => openProfile()} aria-label="Open your profile">
          <span className="world-avatar-wrap"><Avatar url={profile.avatarUrl} name={profile.username} size={null} className="world-avatar" /><b className="level-badge">{level.level}</b></span>
          <div className="world-player-copy"><strong>{profile.username}</strong><span>{profile.leagueName} · {profile.points}/{profile.pointsPerLeague} pts</span><div className="world-xp"><i style={{ width: `${xpShare}%` }} /></div><small>Level {level.level}&nbsp;·&nbsp;{level.maxLevel ? "max" : `${level.xp} / ${level.xpToNext} XP`}</small></div>
        </button>}
    <div className="world-currencies">
      <div className="pill" role="button" tabIndex={0} onClick={() => onNavigate("shop")} onKeyDown={(event) => { if (event.key === "Enter") onNavigate("shop"); }} aria-label={`${profile.gems ?? 0} gems. Open the shop`}><ArtPic kind="currency" k="gems" className="pill-pic" fallback={<Ico name="gem" size={26} />} /><strong>{(profile.gems ?? 0).toLocaleString()}</strong><b><Ico name="plus" size={20} /></b></div>
      <div className="pill" role="button" tabIndex={0} onClick={() => onNavigate("shop")} onKeyDown={(event) => { if (event.key === "Enter") onNavigate("shop"); }} aria-label={`${profile.coins ?? 0} coins. Open the shop`}><ArtPic kind="currency" k="coins" className="pill-pic" fallback={<Ico name="coin" size={26} />} /><strong>{(profile.coins ?? 0).toLocaleString()}</strong><b><Ico name="plus" size={20} /></b></div>
      <button className="world-icon" aria-label="Messages" onClick={() => onNavigate("messages")}><Ico name="mail" size={28} /></button>
      <button className="world-icon" aria-label="Settings" onClick={() => onNavigate("settings")}><Ico name="gear" size={28} /></button>
      <button className="world-icon" aria-label="Log out" onClick={onLogout}><Ico name="logout" size={26} /></button>
    </div>
  </header>;
}

export function WorldRail({ onNavigate }) {
  const friends = useFriendState();
  const friendBadge = friends.requests + friends.invites.length;
  return <aside className="world-rail" aria-label="Realm activities">
    <button onClick={() => onNavigate("quests")}><span><Ico name="scroll" size={40} /></span>Quests</button>
    <button onClick={() => onNavigate("rankings")}><span><Ico name="trophy" size={40} /></span>Rankings</button>
    <button onClick={() => onNavigate("friends")}><span><Ico name="friends" size={40} />{friendBadge > 0 && <b className="rail-badge">{friendBadge}</b>}</span>Friends</button>
    <button onClick={() => onNavigate("forge")}><span><Ico name="anvil" size={40} /></span>Forge</button>
    <button onClick={() => onNavigate("codex")}><span><Ico name="book" size={40} /></span>Codex</button>
  </aside>;
}

// The one main navigation. Settings, mail and log out live in the top bar; Missions and Rewards sit
// under Quests; class lore is reached from the Character screen.
export const NAV_GROUP = { missions: "quests", rewards: "quests", characters: "inventory" };

export function WorldBottomNav({ active, onHome, onNavigate }) {
  const items = [["home", "Home", "home"], ["inventory", "Character", "helmet"], ["arena", "Arena", "swords"], ["shop", "Shop", "cart"], ["quests", "Quests", "scroll"]];
  active = NAV_GROUP[active] || active;
  return <nav className="world-bottom-nav" aria-label="Main navigation">
    {items.map(([key, label, icon]) => <button key={key} className={active === key ? "selected" : ""} aria-current={active === key ? "page" : undefined} onClick={() => key === "home" ? onHome() : onNavigate(key)}><span><Ico name={icon} size={42} /></span>{label}</button>)}
  </nav>;
}

/* ---------- Inventory pieces shared by Character, Shop and Forge ----------
   Every item is a small square slot. Hovering with a mouse shows its card next to it; a click (or a tap
   on a phone) selects it and shows the same card with its buttons in the side panel. */

export function DuelBanner({ duel, home = false, onContinue, onForfeit }) {
  const [confirming, setConfirming] = useState(false);
  if (!duel) return null;
  return <div className={`duel-banner ${home ? "on-home" : ""}`} role="region" aria-label="Duel in progress">
    <div className="duel-banner-copy">
      <span className="eyebrow">{duel.practice ? "PRACTICE DUEL IN PROGRESS" : "DUEL IN PROGRESS"}</span>
      <strong>vs {duel.opponent} · {duel.opponentClass}</strong>
      <small>Turn {duel.turn} · You {duel.myHp} HP · Them {duel.opponentHp} HP{duel.waitingForYou ? " · They are waiting for you" : ""}</small>
    </div>
    <div className="duel-banner-actions">
      {confirming
        ? <><button className="danger" onClick={() => { setConfirming(false); onForfeit(); }}>Yes, end it</button><button className="secondary" onClick={() => setConfirming(false)}>Keep it</button></>
        : <><button onClick={onContinue}>Continue match</button><button className="secondary" onClick={() => setConfirming(true)}>End match</button></>}
    </div>
    {confirming && <p className="duel-banner-warn">{duel.mode === "gauntlet" ? "Ending it ends your Gauntlet run. You keep the rewards from floors already cleared." : duel.practice ? "This is a practice duel, so ending it changes nothing." : "Ending the match counts as a loss and gives your opponent the win."}</p>}
  </div>;
}

// Home is the world: a tall map the player drags around, where each building opens a part of the game.
// The bar along the bottom of the world: the everyday places, and Battle.
const WORLD_BAR = [["quests", "Quests"], ["inventory", "Character"], ["shop", "Market"], ["rankings", "Ranks"]];
const WORLD_BAR_H = 86;

const shortTime = (seconds) => {
  const d = Math.floor(seconds / 86400), h = Math.floor((seconds % 86400) / 3600), m = Math.floor((seconds % 3600) / 60);
  return d > 0 ? `${d}d ${h}h` : h > 0 ? `${h}h ${m}m` : `${m}m`;
};

export function HomeScreen({ profile, content, duel, onTutorial, onSkipTutorial, onContinue, onForfeit, notice, onLogout, onTower, onResult, onWheel, onNavigate }) {
  const friends = useFriendState();
  const friendBadge = friends.requests + friends.invites.length;
  const trialArt = useArtUrl("mode", "trial");
  const giftArt = useArtUrl("quest", "rewards");
  const open = (place) => (place === "tower" ? onTower() : onNavigate(place === "practice" ? "arena" : place));
  const trial = content?.trial;
  return <section className="home-world is-map" aria-label="Your world">
    <WorldMap profile={profile} friendBadge={friendBadge} onOpen={open} bottomInset={WORLD_BAR_H} />
    <WorldTopbar profile={profile} onNavigate={onNavigate} onLogout={onLogout} />
    {trial && <button type="button" className="wm-event" onClick={() => onNavigate("arena")} aria-label={`Weekly Trial: ${trial.name}. ${shortTime(trial.rotatesInSeconds)} left`}>
      <span className="wm-event-art">{trialArt ? <img src={trialArt} alt="" /> : <PlaceIcon opens="story" size={30} />}</span>
      <span className="wm-event-copy"><small>WEEKLY TRIAL</small><strong>{trial.name}</strong><em>{shortTime(trial.rotatesInSeconds)} left</em></span>
    </button>}
    <button type="button" className="wm-gift" onClick={() => onNavigate("rewards")} aria-label="Rewards">
      <span className="wm-gift-art">{giftArt ? <img src={giftArt} alt="" /> : <svg viewBox="0 0 24 24" width="40" height="40" fill="none" stroke="#f0d59a" strokeWidth="1.5" aria-hidden="true"><rect x="3" y="9" width="18" height="12" rx="1.5" fill="#7a1f1f" /><path d="M3 13h18M12 9v12" /><path d="M8 9c-2-3 1-5 4 0 3-5 6-3 4 0" /></svg>}</span>
      <span className="wm-gift-tag">Rewards</span>
    </button>
    <nav className="wm-bar" aria-label="Main" style={{ height: WORLD_BAR_H }}>
      {WORLD_BAR.map(([place, label]) => <button type="button" key={place} className="wm-bar-item" onClick={() => onNavigate(place)}>
        <PlaceIcon opens={place} size={28} /><span>{label}</span>
      </button>)}
      <button type="button" className="wm-battle" onClick={() => onNavigate("arena")}><PlaceIcon opens="arena" size={40} /><span>Battle</span></button>
    </nav>
    <DuelBanner duel={duel} home onContinue={onContinue} onForfeit={onForfeit} />
    {!duel && profile.tutorialDone === false && <div className="duel-banner on-home tutorial-banner" role="region" aria-label="Tutorial">
      <div className="duel-banner-copy"><span className="eyebrow">NEW TO THE ARENA?</span><strong>Learn to duel</strong><small>A guided practice match against a training Shade. Finish it for 150 coins.</small></div>
      <div className="duel-banner-actions"><button onClick={onTutorial}>Start tutorial</button><button className="secondary" onClick={onSkipTutorial}>Skip</button></div>
    </div>}
    {notice && <div className="toast" role="status">{notice}</div>}
    {process.env.NODE_ENV !== "production" && <details className="dev-tools world-dev"><summary>Development test controls</summary><p className="muted">These controls are disabled by the API in production.</p><div className="actions"><button className="secondary" onClick={() => onResult(true)}>Record win</button><button className="secondary" onClick={() => onResult(false)}>Record loss</button><button className="secondary" onClick={onWheel}>Turn Wheel</button></div></details>}
  </section>;
}

/* ---------- Settings (saved to the player's account on the server) ---------- */
// Used only until the server's copy arrives.
export const DEFAULT_SETTINGS = { reduceMotion: false, damageNumbers: true, diceAnimation: true, compactHud: false, pushTurn: true, pushMatchFound: true, pushChallenge: true, pushTimer: true };

export function SettingsModal({ profile, token, settings, defaults, onChange, onClose, onLogout }) {
  const closeRef = useRef(null);
  useEffect(() => {
    closeRef.current?.focus();
    const onKey = (event) => { if (event.key === "Escape") onClose(); };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [onClose]);
  const rows = [
    ["reduceMotion", "Reduce motion", "Calms menu animations and skips dice tumbling."],
    ["diceAnimation", "Dice roll animation", "Show the dice tumbling before they land."],
    ["damageNumbers", "Floating damage numbers", "Show −/+ numbers when a spell lands."],
    ["compactHud", "Compact battle HUD", "Smaller health plates to give the arena more room."]
  ];
  return <div className="modal-scrim" onMouseDown={(event) => { if (event.target === event.currentTarget) onClose(); }}>
    <section className="settings-modal" role="dialog" aria-modal="true" aria-labelledby="settings-title">
      <header className="modal-head">
        <div><span className="eyebrow">RUNE DUEL</span><h2 id="settings-title">Settings</h2></div>
        <button ref={closeRef} className="modal-close" onClick={onClose} aria-label="Close settings">✕</button>
      </header>
      <div className="modal-body">
        <section className="settings-group">
          <h3>Account</h3>
          <dl className="settings-account">
            <div><dt>Mage name</dt><dd>{profile.username}</dd></div>
            <div><dt>Email</dt><dd>{profile.email}</dd></div>
            <div><dt>Class</dt><dd>{profile.className}</dd></div>
            <div><dt>Rank</dt><dd>{profile.leagueName} · {profile.points} / {profile.pointsPerLeague} pts</dd></div>
            <div><dt>Wallet</dt><dd>{(profile.coins ?? 0).toLocaleString()} coins · {(profile.gems ?? 0).toLocaleString()} gems</dd></div>
          </dl>
        </section>
        <section className="settings-group">
          <h3>Gameplay &amp; display</h3>
          {rows.map(([key, title, help]) => <label className="switch-row" key={key}>
            <span><strong>{title}</strong><small>{help}</small></span>
            <input type="checkbox" role="switch" checked={Boolean(settings[key])} onChange={(event) => onChange({ ...settings, [key]: event.target.checked })} />
            <i className="switch" aria-hidden="true" />
          </label>)}
        </section>
        <NotificationSettings token={token} settings={settings} onChange={onChange} />
        <section className="settings-group">
          <h3>Session</h3>
          <div className="settings-actions">
            <button className="secondary" onClick={() => onChange({ ...(defaults || DEFAULT_SETTINGS) })}>Reset preferences</button>
            {profile.isAdmin && <a className="secondary admin-link" href="/admin">Open admin page</a>}
            <button onClick={onLogout}>Log out</button>
          </div>
          <p className="settings-foot">Preferences are saved to your account, so they follow you to any device.</p>
        </section>
      </div>
    </section>
  </div>;
}
