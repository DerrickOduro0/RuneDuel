// The frame around every screen: sign-in, class choice, top bar, navigation, home, settings, banners.

import { NotificationSettings } from "./pwa";
import { sfx, soundPrefs, setSoundPrefs } from "./sfx";
import { useEffect, useRef, useState } from "react";
import { openProfile, request, useFriendState } from "./api";
import { Avatar, ClassPortrait, GAME_SUBTITLE, GAME_TITLE, Ico } from "./ui";
import { ArtPic, useSceneStyle } from "./art";
import { PlaceIcon, WorldMap } from "./worldmap";
import { useArtUrl } from "./art";

// Loads Google's sign-in script once and draws its button. onCredential gets the token Google hands back.
function GoogleButton({ clientId, onCredential, text }) {
  const box = useRef(null);
  const handler = useRef(onCredential);
  handler.current = onCredential;
  useEffect(() => {
    let gone = false;
    const draw = () => {
      if (gone || !box.current || !window.google?.accounts?.id) return;
      window.google.accounts.id.initialize({ client_id: clientId, callback: (response) => handler.current(response.credential), ux_mode: "popup" });
      box.current.innerHTML = "";
      window.google.accounts.id.renderButton(box.current, { theme: "filled_black", size: "large", shape: "pill", text, width: Math.min(352, box.current.clientWidth || 320), logo_alignment: "center" });
    };
    if (window.google?.accounts?.id) draw();
    else {
      let script = document.getElementById("google-gsi");
      if (!script) {
        script = document.createElement("script");
        script.id = "google-gsi";
        script.src = "https://accounts.google.com/gsi/client";
        script.async = true;
        document.head.appendChild(script);
      }
      script.addEventListener("load", draw);
    }
    return () => { gone = true; };
  }, [clientId, text]);
  return <div className="auth-google" ref={box} />;
}

// Sign in, sign up, "forgot password" and, when the page was opened from a reset email, choosing a new password.
export function Auth({ onSubmit, loading, resetToken, notice, onSignedIn, onResetDone }) {
  const [mode, setMode] = useState(resetToken ? "reset" : "login");
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState(notice || "");
  const [problem, setProblem] = useState("");
  const [googleId, setGoogleId] = useState(null);
  // A new player who came through Google: their Google sign-in and a suggested username, until they pick one.
  const [googleSignup, setGoogleSignup] = useState(null);
  useEffect(() => { request("/auth/options").then((o) => setGoogleId(o.googleClientId || null)).catch(() => {}); }, []);
  async function google(credential, username) {
    setBusy(true); setProblem(""); setMessage("");
    try {
      const result = await request("/auth/google", { method: "POST", body: JSON.stringify({ credential, username }) });
      if (result.needsUsername) { setGoogleSignup({ credential, suggestion: result.suggestion, email: result.email }); setMode("google"); }
      else await onSignedIn(result.token);
    } catch (e) { setProblem(e.message); }
    setBusy(false);
  }
  async function send(event, work) {
    event.preventDefault();
    setBusy(true); setProblem(""); setMessage("");
    try { await work(new FormData(event.currentTarget)); } catch (e) { setProblem(e.message); }
    setBusy(false);
  }
  const forgot = (event) => send(event, async (form) => {
    const result = await request("/auth/forgot", { method: "POST", body: JSON.stringify({ identifier: form.get("identifier") }) });
    setMessage(result.message);
  });
  const reset = (event) => send(event, async (form) => {
    if (form.get("password") !== form.get("again")) throw new Error("The two passwords are not the same.");
    const result = await request("/auth/reset", { method: "POST", body: JSON.stringify({ token: resetToken, password: form.get("password") }) });
    onResetDone?.();
    await onSignedIn(result.token);
  });
  const googleArea = googleId && <>
    <GoogleButton clientId={googleId} text={mode === "register" ? "signup_with" : "signin_with"} onCredential={(credential) => google(credential)} />
    <div className="auth-or"><span>or</span></div>
  </>;
  const legal = <p className="auth-legal">By creating an account you agree to the <a href="/terms" target="_blank" rel="noopener">Terms</a> and <a href="/privacy" target="_blank" rel="noopener">Privacy policy</a>. You must be 13 or older.</p>;
  return (
    <section className="panel auth-panel">
      {(mode === "login" || mode === "register") && <div className="tabs">
        <button className={mode === "login" ? "active" : ""} onClick={() => { setMode("login"); setMessage(""); }}>Log in</button>
        <button className={mode === "register" ? "active" : ""} onClick={() => { setMode("register"); setMessage(""); }}>Create account</button>
      </div>}
      {message && <p className="auth-note" role="status">{message}</p>}
      {problem && <p className="auth-problem" role="alert">{problem}</p>}
      {(mode === "login" || mode === "register") && googleArea}
      {mode === "register" && (
        <form onSubmit={(event) => onSubmit(event, "register")}>
          <label>Username<input name="username" required minLength="3" maxLength="20" pattern="[A-Za-z0-9_]+" title="3-20 letters, numbers or underscores" /></label>
          <label>Email<input name="email" type="email" required /></label>
          <label>Password (8+ characters)<input name="password" type="password" minLength="8" required /></label>
          <button disabled={loading}>{loading ? "Creating…" : "Create account"}</button>
          {legal}
        </form>
      )}
      {mode === "login" && (
        <form onSubmit={(event) => onSubmit(event, "login")}>
          <label>Username or email<input name="identifier" required /></label>
          <label>Password<input name="password" type="password" required /></label>
          <button disabled={loading}>{loading ? "Logging in…" : "Log in"}</button>
          <button type="button" className="link-button auth-forgot" onClick={() => { setMode("forgot"); setMessage(""); setProblem(""); }}>Forgot your password?</button>
        </form>
      )}
      {mode === "google" && googleSignup && (
        <form onSubmit={(event) => { event.preventDefault(); google(googleSignup.credential, new FormData(event.currentTarget).get("username")); }}>
          <h2 className="auth-title">Choose your name</h2>
          <p className="auth-help">Signed in with Google as <b>{googleSignup.email}</b>. Pick the name other mages will see. It cannot be changed later.</p>
          <label>Username<input name="username" required minLength="3" maxLength="20" pattern="[A-Za-z0-9_]+" title="3-20 letters, numbers or underscores" defaultValue={googleSignup.suggestion} autoFocus /></label>
          <button disabled={busy}>{busy ? "Creating…" : "Create account"}</button>
          {legal}
          <button type="button" className="link-button auth-forgot" onClick={() => { setGoogleSignup(null); setMode("login"); setProblem(""); }}>Cancel</button>
        </form>
      )}
      {mode === "forgot" && (
        <form onSubmit={forgot}>
          <h2 className="auth-title">Forgot your password?</h2>
          <p className="auth-help">Enter your username or email. We will email you a link to choose a new password.</p>
          <label>Username or email<input name="identifier" required autoFocus /></label>
          <button disabled={busy}>{busy ? "Sending…" : "Send reset link"}</button>
          <button type="button" className="link-button auth-forgot" onClick={() => { setMode("login"); setMessage(""); setProblem(""); }}>Back to log in</button>
        </form>
      )}
      {mode === "reset" && (
        <form onSubmit={reset}>
          <h2 className="auth-title">Choose a new password</h2>
          <p className="auth-help">This signs you out on every other device.</p>
          <label>New password (8+ characters)<input name="password" type="password" minLength="8" autoComplete="new-password" required autoFocus /></label>
          <label>Type it again<input name="again" type="password" minLength="8" autoComplete="new-password" required /></label>
          <button disabled={busy}>{busy ? "Saving…" : "Save and log in"}</button>
          <button type="button" className="link-button auth-forgot" onClick={() => { setMode("forgot"); setProblem(""); }}>Ask for a new link</button>
        </form>
      )}
      <nav className="auth-learn" aria-label="Learn the game">
        <p>A free 1v1 mage duel: roll rune dice like Dagaz, Kenaz and Isa, outguess your rival, and climb ten leagues.</p>
        <a href="/how-to-play">How to play</a><a href="/classes">Classes</a><a href="/runes">All 24 runes</a>
      </nav>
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

// The top bar on every page: the player (portrait, name, level and class), the wallet, mail and settings.
// On inner pages (title given) a second line holds a back button and the page's title.
const shortNumber = (n) => (n >= 1e6 ? `${(n / 1e6).toFixed(n >= 1e7 ? 0 : 1)}M` : n >= 1e5 ? `${Math.round(n / 1e3)}K` : n.toLocaleString());

export function WorldTopbar({ profile, onNavigate, title, eyebrow, onBack }) {
  const level = profile.progress || { level: 1, xp: 0, xpToNext: 100 };
  const xpShare = level.maxLevel ? 100 : Math.min(100, (level.xp / Math.max(1, level.xpToNext)) * 100);
  const wallet = (kind, amount, label, icon) => <button type="button" className="hud-pill" onClick={() => onNavigate("shop")} aria-label={`${amount.toLocaleString()} ${label}. Open the shop`}>
    <ArtPic kind="currency" k={kind} className="hud-pill-pic" fallback={<Ico name={icon} size={18} />} />
    <strong>{shortNumber(amount)}</strong><b aria-hidden="true">+</b>
  </button>;
  return <header className={`world-topbar hud-top ${title ? "is-menu" : ""}`}>
    <div className="hud-row">
      <button type="button" className="hud-player" onClick={() => openProfile()} aria-label={`Your profile: ${profile.username}, level ${level.level} ${profile.className || ""}`}>
        <span className="hud-portrait"><Avatar url={profile.avatarUrl} name={profile.username} size={null} className="hud-avatar" /></span>
        <span className="hud-who">
          <strong>{profile.username}</strong>
          <span>Lv. {level.level}{profile.className ? <> · {profile.className}</> : null}</span>
          <i className="hud-xp"><i style={{ width: `${xpShare}%` }} /></i>
        </span>
      </button>
      <div className="hud-wallet">
        {wallet("coins", profile.coins ?? 0, "coins", "coin")}
        {wallet("gems", profile.gems ?? 0, "gems", "gem")}
        <button type="button" className="hud-icon" aria-label="Messages" onClick={() => onNavigate("messages")}><Ico name="mail" size={22} /></button>
        <button type="button" className="hud-icon" aria-label="Settings" onClick={() => onNavigate("settings")}><Ico name="gear" size={22} /></button>
      </div>
    </div>
    {title && <div className="hud-page">
      {onBack && <button type="button" className="hud-back" onClick={onBack} aria-label="Back"><span aria-hidden="true">‹</span></button>}
      <div className="hud-title">{eyebrow && <small>{eyebrow}</small>}<strong>{title}</strong></div>
    </div>}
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

// The one main navigation. Settings, mail and log out live in the top bar; class lore is reached from the
// Character screen. Quests are not here: the Quest Board on the world map and the Rewards button open them.
export const NAV_GROUP = { characters: "inventory" };

export function WorldBottomNav({ active, onNavigate }) {
  const items = [["inventory", "Character"], ["shop", "Market"], ["rankings", "Ranks"]];
  active = NAV_GROUP[active] || active;
  return <nav className="world-bottom-nav hud-bar" aria-label="Main navigation">
    {items.map(([key, label]) => <button type="button" key={key} className={`hud-bar-item ${active === key ? "selected" : ""}`} aria-current={active === key ? "page" : undefined} onClick={() => onNavigate(key)}>
      <PlaceIcon opens={key} size={26} /><span>{label}</span>
    </button>)}
    <button type="button" className={`hud-battle ${active === "arena" ? "selected" : ""}`} aria-current={active === "arena" ? "page" : undefined} onClick={() => onNavigate("arena")}><PlaceIcon opens="arena" size={34} /><span>Battle</span></button>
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
    {confirming && <p className="duel-banner-warn">{duel.mode === "tower" || duel.mode === "gauntlet" ? "Ending it counts as a loss on this floor. Floors you have cleared stay cleared." : duel.practice ? "This is a practice duel, so ending it changes nothing." : "Ending the match counts as a loss and gives your opponent the win."}</p>}
  </div>;
}

// Home is the world: a tall map the player drags around, where each building opens a part of the game.
// The height of the bottom bar, so the bottom of the world can be pulled up above it.
const WORLD_BAR_H = 84;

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
    <WorldTopbar profile={profile} onNavigate={onNavigate} />
    {trial && <button type="button" className="wm-event" onClick={() => onNavigate("arena")} aria-label={`Weekly Trial: ${trial.name}. ${shortTime(trial.rotatesInSeconds)} left`}>
      <span className="wm-event-art"><img src={trialArt || "/world/default-event.jpg"} alt="" /></span>
      <span className="wm-event-copy"><small>WEEKLY TRIAL</small><strong>{trial.name}</strong><em>{shortTime(trial.rotatesInSeconds)} left</em></span>
    </button>}
    <button type="button" className="wm-gift" onClick={() => onNavigate("rewards")} aria-label="Rewards">
      <span className="wm-gift-art">{giftArt ? <img src={giftArt} alt="" /> : <svg viewBox="0 0 24 24" width="40" height="40" fill="none" stroke="#f0d59a" strokeWidth="1.5" aria-hidden="true"><rect x="3" y="9" width="18" height="12" rx="1.5" fill="#7a1f1f" /><path d="M3 13h18M12 9v12" /><path d="M8 9c-2-3 1-5 4 0 3-5 6-3 4 0" /></svg>}</span>
      <span className="wm-gift-tag">Rewards</span>
    </button>
    <WorldBottomNav active="home" onNavigate={onNavigate} />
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

// Sound is set per device, not per account: a phone and a laptop want different volumes.
function SoundSettings() {
  const [prefs, setPrefs] = useState(soundPrefs);
  const update = (next) => { setSoundPrefs(next); setPrefs(soundPrefs()); };
  return <section className="settings-group">
    <h3>Sound</h3>
    <label className="switch-row">
      <span><strong>Sound effects</strong><small>Dice, clashes, spells and rewards. Saved on this device.</small></span>
      <input type="checkbox" role="switch" checked={prefs.on} onChange={(event) => { update({ on: event.target.checked }); if (event.target.checked) sfx.seal(); }} />
      <i className="switch" aria-hidden="true" />
    </label>
    <label className="sound-row">
      <span><strong>Volume</strong></span>
      <b>{Math.round(prefs.volume * 100)}%</b>
      <input type="range" min="0" max="1" step="0.05" value={prefs.volume} disabled={!prefs.on} aria-label="Sound volume"
        onChange={(event) => update({ volume: Number(event.target.value) })} onPointerUp={() => sfx.coin()} />
    </label>
  </section>;
}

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
        <SoundSettings />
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
