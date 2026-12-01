// Shared building blocks: icons, avatars, item and talisman art, item cards and tooltips, mage figures.

import { useCallback, useEffect, useLayoutEffect, useRef, useState } from "react";
import { checkStatus, localTime, wakeListeners } from "./api";
import { slug, useArt } from "./art";

// Players see this instead of the game while maintenance is on. It checks again by itself.
export function MaintenanceScreen({ state, onLogout, onAdminSignIn }) {
  const [checking, setChecking] = useState(false);
  async function again() { setChecking(true); await checkStatus(); setTimeout(() => setChecking(false), 600); }
  return <div className="maintenance-screen" role="alert">
    <div className="maintenance-card">
      <span className="maintenance-icon" aria-hidden="true"><Ico name="gear" size={42} /></span>
      <h1>Down for maintenance</h1>
      <p>{state.message || "Rune Duel is being updated. We will be back shortly."}</p>
      {state.backAtUtc && <p className="maintenance-back">Expected back: <b>{localTime(state.backAtUtc)}</b></p>}
      <p className="muted">This page checks every minute and opens the game as soon as it is back.</p>
      <div className="actions"><button onClick={again} disabled={checking}>{checking ? "Checking…" : "Check now"}</button>{onLogout && <button className="secondary" onClick={onLogout}>Log out</button>}</div>
      {onAdminSignIn && <button type="button" className="link-button maintenance-admin" onClick={onAdminSignIn}>Admin sign in</button>}
    </div>
  </div>;
}

// A player's picture, or their first letter when they have none.
export function Avatar({ url, name, size = 42, className = "" }) {
  const [failed, setFailed] = useState(false);
  useEffect(() => setFailed(false), [url]);
  // size null: the stylesheet decides the size (the home profile chip).
  return <span className={`avatar ${className}`} style={size ? { width: size, height: size, fontSize: size * 0.42 } : undefined}>
    {url && !failed ? <img src={url} alt="" onError={() => setFailed(true)} /> : (name || "?").slice(0, 1).toUpperCase()}
  </span>;
}

export function WakeNotice() {
  const [waking, setWakingState] = useState(false);
  useEffect(() => { wakeListeners.add(setWakingState); return () => wakeListeners.delete(setWakingState); }, []);
  if (!waking) return null;
  return <div className="wake-notice" role="status"><i aria-hidden="true" />Waking the server… this can take up to a minute.</div>;
}

export function StatChips({ stats, attributes, compact = false }) {
  const list = (attributes || []).filter((item) => (stats?.[item.key] || 0) > 0);
  if (!list.length) return null;
  return <span className={`stat-chips ${compact ? "is-compact" : ""}`}>{list.map((item) => <span key={item.key} className={`stat-chip stat-${item.key}`} title={`${item.name}: ${item.effect}`}>{item.icon} +{stats[item.key]}{compact ? "" : ` ${item.name}`}</span>)}</span>;
}

export const ICONS = {
  home: "M3 11l9-8 9 8 M5 10v10h5v-6h4v6h5V10",
  helmet: "M6 20V10a6 6 0 0 1 12 0v10z M6 12h12 M12 12v8 M9 15.5h.01 M15 15.5h.01",
  bag: "M6 8h12l1 12H5L6 8z M9 8V6a3 3 0 0 1 6 0v2 M5 13h14",
  cart: "M3 4h3l2 11h10l2-8H7 M9 20.2h.01 M17 20.2h.01",
  anvil: "M3 7h11a4 4 0 0 0 4 4h3v2h-4l-2 2v2h3v3H7v-3h3v-2l-3-3H5a2 2 0 0 1-2-2V7z",
  gear: "M12 9a3 3 0 1 0 0 6a3 3 0 1 0 0-6 M12 3v3 M12 18v3 M3 12h3 M18 12h3 M5.6 5.6l2.1 2.1 M16.3 16.3l2.1 2.1 M18.4 5.6l-2.1 2.1 M7.7 16.3l-2.1 2.1",
  scroll: "M6 3h12a2 2 0 0 1 2 2v13a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2V3z M6 3a2 2 0 0 0-2 2v1h2 M9.5 9h7 M9.5 13h7 M9.5 17h4",
  trophy: "M7 4h10v5a5 5 0 0 1-10 0V4z M7 6H4v2a3 3 0 0 0 3 3 M17 6h3v2a3 3 0 0 1-3 3 M12 14v4 M8 21h8 M9 18h6",
  friends: "M9 5a3 3 0 1 0 0 6a3 3 0 1 0 0-6 M3 20c0-3.3 2.7-6 6-6s6 2.7 6 6 M17 7a2.5 2.5 0 1 0 0 5a2.5 2.5 0 1 0 0-5 M16.5 14.2c2.9.2 4.5 2.3 4.5 5.8",
  mail: "M3 6h18v12H3z M3 7l9 7 9-7",
  gem: "M7 4h10l4 5-9 11L3 9l4-5z M3 9h18 M9.5 4L12 9l2.5-5 M12 9v11",
  coin: "M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18 M12 7.5l1.5 3 3.3.4-2.4 2.3.6 3.3-3-1.6-3 1.6.6-3.3-2.4-2.3 3.3-.4z",
  plus: "M12 6v12 M6 12h12",
  chevron: "M9 5l7 7-7 7",
  logout: "M10 4H5v16h5 M14 8l4 4-4 4 M18 12H9",
  swords: "M4 4l11 11 M13 17l4-4 M15 15l4 4 M20 4L9 15 M7 13l4 4 M9 15l-4 4 M19.6 19.6h.01 M4.4 19.6h.01",
  crown: "M3 18h18 M4 18L3 8l5 4 4-7 4 7 5-4-1 10",
  book: "M12 6c-2-2-5-2.5-8-2v14c3-.5 6 0 8 2 2-2 5-2.5 8-2V4c-3-.5-6 0-8 2z M12 6v14",
  rune: "M9 3v18 M9 8l7-5 M9 13l7 5 M5 21h8",
  check: "M5 12l5 5 9-10"
};

export function Ico({ name, size = 28 }) {
  return <svg className="ico" viewBox="0 0 24 24" width={size} height={size} fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d={ICONS[name]} /></svg>;
}

// A phone or tablet: no mouse to hover with, so the help text talks about tapping.
export const touchScreen = () => typeof window !== "undefined" && window.matchMedia?.("(hover: none)").matches;

export function useItemTip() {
  const [tip, setTip] = useState(null);
  const bind = useCallback((content) => ({
    onPointerEnter: (event) => { if (event.pointerType === "mouse") setTip({ rect: event.currentTarget.getBoundingClientRect(), content }); },
    onPointerLeave: () => setTip(null),
    onPointerDown: () => setTip(null)
  }), []);
  const layer = tip ? <ItemTipLayer rect={tip.rect}>{tip.content}</ItemTipLayer> : null;
  return [bind, layer];
}

export function ItemTipLayer({ rect, children }) {
  const ref = useRef(null);
  const [pos, setPos] = useState(null);
  useLayoutEffect(() => {
    const el = ref.current;
    if (!el) return;
    const w = el.offsetWidth, h = el.offsetHeight, gap = 10;
    let left = rect.right + gap;
    if (left + w > window.innerWidth - 8) left = rect.left - w - gap;
    left = Math.max(8, left);
    const top = Math.max(8, Math.min(rect.top - 6, window.innerHeight - h - 8));
    setPos({ left, top });
  }, [rect]);
  return <div ref={ref} className="item-tip" role="tooltip" style={pos ? { left: pos.left, top: pos.top } : { left: -9999, top: 0 }}>{children}</div>;
}

// The card used both in the hover tooltip and in the side panel.
export function ItemCard({ art, name, rarity = "common", typeLine, stats, attributes, description, children, hint }) {
  const hasStats = Object.values(stats || {}).some(Boolean);
  return <div className={`item-card rarity-${rarity}`}>
    <div className="item-card-head">
      {art && <span className="item-card-art">{art}</span>}
      <div><strong>{name}</strong><span className="item-card-type"><b className={`rarity-label rarity-${rarity}`}>{rarity}</b>{typeLine ? ` · ${typeLine}` : ""}</span></div>
    </div>
    {hasStats && <StatChips stats={stats} attributes={attributes} />}
    {description && <p className="item-card-desc">{description}</p>}
    {children}
    {hint && <p className="item-card-hint">{hint}</p>}
  </div>;
}

// name: shown under the picture (with the badge under it), so a player can read the grid without tapping.
export function SlotTile({ art, rarity = "common", selected, equipped, locked, owned, badge, tip, onClick, onDoubleClick, label, drag, name }) {
  return <button type="button" className={`slot-tile rarity-${rarity} ${name ? "has-name" : ""} ${selected ? "is-selected" : ""} ${equipped ? "is-equipped" : ""} ${locked ? "is-locked" : ""} ${owned ? "is-owned" : ""}`}
    aria-label={label} aria-pressed={selected ? true : undefined} onClick={onClick} onDoubleClick={onDoubleClick} {...(tip || {})} {...(drag || {})}>
    <span className="slot-tile-art">{art}</span>
    {name && <span className="slot-name">{name}</span>}
    {equipped && <i className="slot-flag is-worn" aria-hidden="true">E</i>}
    {owned && !equipped && <i className="slot-flag is-owned" aria-hidden="true">✓</i>}
    {locked && <i className="slot-flag is-locked" aria-hidden="true">🔒</i>}
    {badge && <span className="slot-badge">{badge}</span>}
  </button>;
}

export const emptyCells = (count, columns, min) => Math.max(min, Math.ceil(count / columns) * columns) - count;

export const itemArt = (item) => <ItemArt item={item} className="tile-art" />;

export const talismanArt = (talisman) => <TalismanMedal talisman={talisman} size="sm" />;

export const SLOT_GLYPH = { helmet: "♜", mantle: "✦", armor: "▣", sigil: "❖", ring: "◎", charm: "✧", frame: "⬡" };

export function formatClock(seconds) {
  const m = Math.floor(seconds / 60);
  return `${m}:${String(seconds % 60).padStart(2, "0")}`;
}

/* ---------- Mage figures ---------- */
// Uses the illustrated character at /characters/<class>.png when that file exists,
// and falls back to the drawn mage below when it does not.
// The name shown as the logo on the home screen.
export const GAME_TITLE = "Rune Duel";

export const GAME_SUBTITLE = "The Arcane Arena";

export const missingArt = new Set();

// Item pictures that failed to load, so the symbol is shown without asking the server again.
export const missingItemArt = new Set();

// The item's picture, or its symbol until a picture exists at item.image (default /items/<key>.png).
export function ItemArt({ item, className }) {
  const src = item?.image || (item?.key ? `/items/${item.key}.png` : "");
  const [failed, setFailed] = useState(!src || missingItemArt.has(src));
  useEffect(() => { setFailed(!src || missingItemArt.has(src)); }, [src]);
  return <span className={`${className} ${failed ? "" : "has-art"}`}>
    {failed ? item?.icon : <img src={src} alt="" draggable={false} loading="lazy" onError={() => { missingItemArt.add(src); setFailed(true); }} />}
  </span>;
}

// The class picture at /characters/<class>.png on a class card, or its rune until a picture exists.
export function ClassPortrait({ item }) {
  const key = item.name.toLowerCase();
  const uploaded = useArt()?.class?.[slug(item.name)];
  const [failed, setFailed] = useState(missingArt.has(key));
  if (uploaded) return <div className="class-portrait" aria-hidden="true"><img src={uploaded} alt="" draggable={false} loading="lazy" /></div>;
  if (failed) return <div className="class-glyph">{item.runes?.[0]?.symbol || item.name.slice(0, 1)}</div>;
  return <div className="class-portrait" aria-hidden="true">
    <img src={`/characters/${key}.png`} alt="" draggable={false} loading="lazy" onError={() => { missingArt.add(key); setFailed(true); }} />
  </div>;
}

export function MageFigure({ cls, flip, pose, art: forced }) {
  const key = (cls || "Flamecaller").toLowerCase();
  // Class art first, then the shared hero art, then the drawn mage.
  // A forced art name (the Shade) is tried before the class art.
  const pick = () => [forced, key, "hero"].filter(Boolean).find((name) => !missingArt.has(name)) || null;
  const [art, setArt] = useState(pick);
  useEffect(() => { setArt(pick()); }, [key, forced]);
  // A picture uploaded on the admin page wins: the class art, or for the Shade any Shade portrait.
  const all = useArt();
  const uploaded = forced ? (all?.shade?.hard || all?.shade?.easy || all?.shade?.master || "") : (all?.class?.[slug(cls || "Flamecaller")] || "");
  const [uploadFailed, setUploadFailed] = useState(false);
  useEffect(() => { setUploadFailed(false); }, [uploaded]);
  if (uploaded && !uploadFailed) {
    return <div className={`mage mage-${key} has-art art-${forced || key} ${flip ? "is-flipped" : ""}`} data-pose={pose || "idle"} aria-hidden="true">
      <i className="mage-shadow" />
      <img className="mage-svg mage-art" src={uploaded} alt="" draggable={false} onError={() => setUploadFailed(true)} />
    </div>;
  }
  if (art) {
    return <div className={`mage mage-${key} has-art art-${art} ${flip ? "is-flipped" : ""}`} data-pose={pose || "idle"} aria-hidden="true">
      <i className="mage-shadow" />
      <img className="mage-svg mage-art" src={`/characters/${art}.png`} alt="" draggable={false} onError={() => { missingArt.add(art); setArt(pick()); }} />
    </div>;
  }
  return <div className={`mage mage-${key} ${flip ? "is-flipped" : ""}`} data-pose={pose || "idle"} aria-hidden="true">
    <i className="mage-shadow" />
    <svg className="mage-svg" viewBox="0 0 200 280">
      <defs>
        <linearGradient id={`mg-${key}`} x1="0" y1="0" x2="0" y2="1"><stop offset="0" style={{ stopColor: "var(--m2)" }} /><stop offset="1" style={{ stopColor: "var(--m1)" }} /></linearGradient>
        <radialGradient id={`mo-${key}`}><stop offset="0" stopColor="#fff" stopOpacity=".95" /><stop offset=".4" style={{ stopColor: "var(--orb)" }} /><stop offset="1" style={{ stopColor: "var(--orb)" }} stopOpacity="0" /></radialGradient>
      </defs>
      <g className="mage-figure">
        <path className="m-line" d="M64 112 C50 168 36 220 28 258 L164 258 C156 220 142 168 128 112 Z" fill={`url(#mg-${key})`} />
        <path className="m-front" d="M80 122 C74 172 68 216 64 258 L132 258 C128 216 122 172 116 122 Z" />
        <path className="m-trim-line" d="M30 252 L162 252" />
        {key === "gravebound" && <path className="m-line" d="M28 258 L40 242 L52 258 L66 240 L80 258 L96 243 L110 258 L126 241 L140 258 L152 244 L164 258 Z" style={{ fill: "var(--m1)" }} />}
        <path className="m-line m-mantle" d="M60 110 C72 94 124 94 136 110 C142 130 126 142 98 142 C70 142 54 130 60 110 Z" />
        {key === "frostwarden" && <><ellipse className="m-pauldron" cx="64" cy="112" rx="17" ry="11" /><ellipse className="m-pauldron" cx="132" cy="112" rx="17" ry="11" /></>}
        <path className="m-trim-line" d="M72 178 Q98 190 124 178" />
        <path className="m-emblem" d="M98 176 L106 186 L98 196 L90 186 Z" />
        <path className="m-arm" d="M68 126 C54 146 50 168 58 188" />
        <path className="m-line m-hood" d="M98 38 C70 38 60 68 64 98 C68 124 84 136 98 136 C112 136 128 124 132 98 C136 68 126 38 98 38 Z" />
        <path className="m-hood-rim" d="M76 62 C84 48 112 48 120 62" />
        <ellipse className="m-face" cx="100" cy="88" rx="19" ry="23" />
        <ellipse className="m-eye" cx="94" cy="86" rx="3.4" ry="2.4" /><ellipse className="m-eye" cx="108" cy="86" rx="3.4" ry="2.4" />
      </g>
      <g className="mage-staff">
        <path className="m-arm" d="M120 128 C138 130 148 146 148 170" />
        <path className="m-staff" d="M152 70 L146 262" />
        <circle className="m-hand" cx="148" cy="172" r="8" />
        {key === "flamecaller" && <path className="m-flame" d="M152 24 C140 38 142 50 152 56 C162 50 164 38 152 24 Z" />}
        {key === "frostwarden" && <path className="m-crystal" d="M152 26 L164 50 L152 74 L140 50 Z M140 50 L164 50" />}
        {key === "fateweaver" && <g className="m-ring"><ellipse cx="152" cy="52" rx="26" ry="9" /><circle cx="126" cy="52" r="3" /><circle cx="178" cy="52" r="3" /></g>}
        {key === "gravebound" && <g className="m-skull"><path d="M152 30 C142 30 138 40 140 48 C141 52 144 54 144 58 L160 58 C160 54 163 52 164 48 C166 40 162 30 152 30 Z" /><circle cx="147" cy="45" r="3" /><circle cx="157" cy="45" r="3" /></g>}
        <circle className="m-orb" cx="152" cy="54" r="24" fill={`url(#mo-${key})`} />
        {key !== "frostwarden" && key !== "gravebound" && <circle className="m-orb-core" cx="152" cy="54" r="7" />}
      </g>
    </svg>
  </div>;
}

/* ---------- Combat: 3D dice, the three-circle ring and the duel screen ----------
   The server still decides every roll. These pieces only animate and display what it returns. */

// A talisman drawn as a curled paper slip: a brushed-ink rune down the middle and a red seal at the foot.
// Each talisman has its own rune; the shape is the same for all.
export const TALISMAN_RUNES = { "lucky-knot": "ᛃ", "mirror-shard": "ᛞ", "ember-coal": "ᚲ", "iron-seal": "ᛉ", "gamblers-coin": "ᛈ", "patient-stone": "ᛁ", "second-wind": "ᛒ", "twin-mark": "ᛗ" };

export function TalismanMedal({ talisman, size = "md" }) {
  const uploaded = useArt()?.talisman?.[talisman?.key];
  if (uploaded) return <span className={`talisman-slip talisman-pic size-${size}`} aria-hidden="true"><img src={uploaded} alt="" draggable={false} loading="lazy" /></span>;
  // The admin sets the symbol drawn on the slip; the built-in rune is the fallback.
  const rune = talisman?.icon || TALISMAN_RUNES[talisman?.key] || "ᚱ";
  const id = `slip-${talisman?.key || "x"}-${size}`;
  return <span className={`talisman-slip size-${size} ${talisman ? "" : "is-empty"}`} aria-hidden="true">
    <svg viewBox="0 0 64 112">
      <defs>
        <linearGradient id={`${id}-paper`} x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#fbf0d6" /><stop offset=".55" stopColor="#f1dcb2" /><stop offset="1" stopColor="#dcbb85" />
        </linearGradient>
        <linearGradient id={`${id}-shade`} x1="0" y1="0" x2="1" y2="0">
          <stop offset="0" stopColor="#8a5a2a" stopOpacity=".28" /><stop offset=".35" stopColor="#8a5a2a" stopOpacity="0" /><stop offset=".8" stopColor="#8a5a2a" stopOpacity="0" /><stop offset="1" stopColor="#8a5a2a" stopOpacity=".3" />
        </linearGradient>
      </defs>
      <path className="slip-paper" d="M18 4 C30 2 44 3 56 2 C52 22 58 40 54 58 C50 76 58 92 50 108 C38 110 22 109 10 110 C14 92 6 76 10 58 C14 40 8 22 18 4 Z" fill={`url(#${id}-paper)`} />
      <path d="M18 4 C30 2 44 3 56 2 C52 22 58 40 54 58 C50 76 58 92 50 108 C38 110 22 109 10 110 C14 92 6 76 10 58 C14 40 8 22 18 4 Z" fill={`url(#${id}-shade)`} />
      <path className="slip-ink" d="M22 12 C30 9 40 10 48 9 M24 14 C22 34 26 50 22 66 C19 80 24 92 19 102 M46 12 C44 32 48 50 44 66 C41 80 46 92 42 102" fill="none" />
      <text className="slip-rune" x="34" y="50" textAnchor="middle">{rune}</text>
      <path className="slip-ink thin" d="M27 62 C31 60 37 60 41 62 M28 68 C32 66 36 66 40 68" fill="none" />
      <rect className="slip-seal" x="26" y="80" width="16" height="16" rx="2" transform="rotate(-6 34 88)" />
      <text className="slip-seal-mark" x="34" y="92" textAnchor="middle" transform="rotate(-6 34 88)">{rune}</text>
    </svg>
  </span>;
}

export function TalismanCard({ talisman, children }) {
  return <article className={`card talisman-card ${talisman.equipped ? "is-equipped" : ""}`}>
    <div className="talisman-card-head"><TalismanMedal talisman={talisman} size="lg" /><h3>{talisman.name}</h3></div>
    <span className="item-kind">{talisman.active ? "Use in duel" : "Triggers itself"}{talisman.charges ? ` · ${talisman.charges}× per duel` : " · always on"}</span>
    <p className="talisman-effect">{talisman.effect}</p>
    {talisman.drawback ? <p className="talisman-drawback"><b>Cost:</b> {talisman.drawback}</p> : <p className="talisman-drawback is-none">No drawback</p>}
    {children}
  </article>;
}
