// The home world: one tall map the player drags around with a finger (or the mouse wheel), with the Tower
// at the far top. Each building opens a part of the game. The admin uploads the map and building pictures
// (Pictures tab) and moves buildings (World tab); until then everything is drawn here.

import { useCallback, useEffect, useLayoutEffect, useRef, useState } from "react";
import { useArtUrl } from "./art";
import "../worldmap.css";

// Mirrors the server's defaults (WorldMap.cs), so the world draws at once and still works offline.
export const DEFAULT_WORLD = {
  width: 1000, height: 2600,
  buildings: [
    { key: "tower", name: "The Tower", opens: "tower", x: 500, y: 840, size: 340 },
    { key: "library", name: "Library", opens: "codex", x: 215, y: 1130, size: 220 },
    { key: "hall", name: "Hall of Ranks", opens: "rankings", x: 780, y: 1210, size: 260 },
    { key: "shrine", name: "Old Shrine", opens: "story", x: 500, y: 1420, size: 190 },
    { key: "forge", name: "Forge", opens: "forge", x: 235, y: 1700, size: 250 },
    { key: "market", name: "Market", opens: "shop", x: 770, y: 1760, size: 260 },
    { key: "tavern", name: "Tavern", opens: "friends", x: 225, y: 2110, size: 230 },
    { key: "quests", name: "Quest Board", opens: "quests", x: 790, y: 2140, size: 170 },
    { key: "armory", name: "Armory", opens: "inventory", x: 150, y: 2440, size: 210 },
    { key: "arena", name: "Arena", opens: "arena", x: 520, y: 2470, size: 360 }
  ]
};

let cachedWorld = null;
export function useWorldLayout() {
  const [world, setWorld] = useState(cachedWorld || DEFAULT_WORLD);
  useEffect(() => {
    let live = true;
    fetch("/api/v1/world").then((r) => (r.ok ? r.json() : null)).then((data) => {
      if (live && data?.buildings?.length) { cachedWorld = data; setWorld(data); }
    }).catch(() => {});
    return () => { live = false; };
  }, []);
  return world;
}

const CAMERA_KEY = "runeWorldCamera";
const clamp = (v, lo, hi) => Math.max(lo, Math.min(hi, v));

// Drawn stand-ins until the admin uploads a picture. Each is drawn bottom-up in a box `ratio` times taller than wide.
const SHAPES = {
  tower: { ratio: 2.2, svg: <svg viewBox="0 0 160 352" aria-hidden="true">
    <defs><linearGradient id="tw" x1="0" x2="1"><stop offset="0" stopColor="#262d38" /><stop offset=".5" stopColor="#3a4556" /><stop offset="1" stopColor="#1f252e" /></linearGradient>
      <radialGradient id="twg"><stop offset="0" stopColor="#b8c8ff" stopOpacity=".9" /><stop offset="1" stopColor="#5b7cfa" stopOpacity="0" /></radialGradient></defs>
    <circle cx="80" cy="34" r="34" fill="url(#twg)" className="wm-glow" />
    <path d="M80 6l12 34H68z" fill="#8aa4ff" />
    <path d="M62 40h36v40l8 10v70l10 12v96l12 14v40H32v-40l12-14v-96l10-12V90l8-10z" fill="url(#tw)" stroke="#8aa4ff" strokeWidth="1.6" />
    <path d="M54 90h52M44 172h72M32 282h96" stroke="#8aa4ff" strokeWidth="2" opacity=".7" />
    <path d="M32 352v-30l-14 8v22zM128 352v-30l14 8v22z" fill="#1f252e" stroke="#8aa4ff" strokeWidth="1.2" />
    {[[80, 56], [72, 110], [88, 110], [80, 140], [64, 196], [80, 196], [96, 196], [72, 236], [88, 236], [56, 300], [80, 300], [104, 300]].map(([x, y]) => <rect key={`${x}-${y}`} x={x - 4} y={y} width="8" height="13" rx="4" fill="#ffd98a" opacity=".85" />)}
    <path d="M70 352v-26a10 10 0 0120 0v26" fill="#11151b" stroke="#f0c66e" strokeWidth="1.5" />
  </svg> },
  library: { ratio: .8, svg: <svg viewBox="0 0 120 96" aria-hidden="true"><path d="M8 40L60 10l52 30v56H8z" fill="#232a35" stroke="#8aa4ff" strokeWidth="2" /><path d="M24 50v38M44 50v38M76 50v38M96 50v38" stroke="#8aa4ff" strokeWidth="4" /><path d="M52 96V70h16v26" fill="#ffd98a" opacity=".7" /><circle cx="60" cy="32" r="6" fill="#ffd98a" opacity=".8" /></svg> },
  hall: { ratio: .8, svg: <svg viewBox="0 0 120 96" aria-hidden="true"><path d="M10 40L60 8l50 32v56H10z" fill="#1f2631" stroke="#8aa4ff" strokeWidth="2" /><path d="M44 96V62a16 16 0 0132 0v34" fill="#161b22" stroke="#8aa4ff" strokeWidth="2" /><path d="M20 46v38M100 46v38" stroke="#8aa4ff" strokeWidth="3" /><path d="M60 8V0M52 2h16" stroke="#f0c66e" strokeWidth="2.5" /></svg> },
  shrine: { ratio: .9, svg: <svg viewBox="0 0 100 90" aria-hidden="true"><path d="M20 90V40h60v50" fill="#232a35" stroke="#b07cff" strokeWidth="2" /><path d="M10 40l40-30 40 30z" fill="#2c2340" stroke="#b07cff" strokeWidth="2" /><circle cx="50" cy="62" r="10" fill="#c9a6ff" opacity=".75" className="wm-glow" /></svg> },
  forge: { ratio: .82, svg: <svg viewBox="0 0 112 92" aria-hidden="true"><path d="M8 40h96v52H8z" fill="#2a1d16" stroke="#e0806a" strokeWidth="2" /><path d="M2 42L56 10l54 32" fill="none" stroke="#e0806a" strokeWidth="3" /><path d="M78 26V2h12v32" fill="#2a1d16" stroke="#e0806a" strokeWidth="2" /><path d="M40 92V66h32v26" fill="#ff8a3c" opacity=".9" className="wm-glow" /></svg> },
  market: { ratio: .73, svg: <svg viewBox="0 0 118 86" aria-hidden="true"><path d="M6 30h106v56H6z" fill="#20262f" stroke="#f0c66e" strokeWidth="2" /><path d="M2 30l12-24h90l12 24" fill="#3a2a12" stroke="#f0c66e" strokeWidth="2" /><path d="M14 30c0 8 14 8 14 0 0 8 14 8 14 0 0 8 14 8 14 0 0 8 14 8 14 0 0 8 14 8 14 0 0 8 14 8 14 0" fill="#f0c66e" opacity=".85" /><rect x="24" y="52" width="22" height="34" fill="#161b22" stroke="#f0c66e" /><rect x="62" y="50" width="34" height="18" fill="#f0c66e" opacity=".35" /></svg> },
  tavern: { ratio: .77, svg: <svg viewBox="0 0 96 74" aria-hidden="true"><path d="M6 28h84v46H6z" fill="#1c222b" stroke="#8aa4ff" strokeWidth="2" /><path d="M0 30L48 2l48 28" fill="#252d39" stroke="#8aa4ff" strokeWidth="2" /><rect x="18" y="40" width="16" height="14" fill="#ffd98a" opacity=".75" /><rect x="62" y="40" width="16" height="14" fill="#ffd98a" opacity=".75" /><path d="M40 74V54h16v20" fill="#161b22" stroke="#8aa4ff" /></svg> },
  quests: { ratio: .95, svg: <svg viewBox="0 0 74 70" aria-hidden="true"><path d="M10 70V20M64 70V20" stroke="#8aa4ff" strokeWidth="4" /><rect x="4" y="8" width="66" height="40" rx="3" fill="#2a2312" stroke="#f0c66e" strokeWidth="2" /><path d="M14 18h20M14 26h30M14 34h16M48 16l10 6-10 6" stroke="#ffe2a0" strokeWidth="2" fill="none" /></svg> },
  armory: { ratio: .85, svg: <svg viewBox="0 0 100 85" aria-hidden="true"><path d="M8 32h84v53H8z" fill="#1f2631" stroke="#8aa4ff" strokeWidth="2" /><path d="M4 34L50 6l46 28" fill="#252d39" stroke="#8aa4ff" strokeWidth="2" /><path d="M50 48l12 5v10c0 7-5 12-12 15-7-3-12-8-12-15V53z" fill="#5b7cfa" opacity=".8" /></svg> },
  arena: { ratio: .7, svg: <svg viewBox="0 0 150 104" aria-hidden="true"><ellipse cx="75" cy="92" rx="72" ry="12" fill="#11151b" /><path d="M8 40h134v52H8z" fill="#232a35" stroke="#f0c66e" strokeWidth="2.5" /><path d="M8 40c20-14 114-14 134 0" fill="none" stroke="#f0c66e" strokeWidth="2.5" /><path d="M24 50v34M44 50v36M64 50v38M86 50v38M106 50v36M126 50v34" stroke="#8aa4ff" strokeWidth="3" /><path d="M60 22L75 4l15 18M75 4v28" fill="none" stroke="#ffe2a0" strokeWidth="2.5" /></svg> }
};

function Building({ b, scale, status, badge, highlight, onTap, suppress }) {
  const art = useArtUrl("building", b.key);
  const shape = SHAPES[b.key] || SHAPES.tavern;
  const w = b.size * scale;
  const [ratio, setRatio] = useState(shape.ratio);
  return <button type="button" className={`wm-building wm-${b.key} ${highlight ? "is-main" : ""}`}
    style={{ left: b.x * scale, top: b.y * scale, width: w, "--art-h": `${w * ratio}px` }}
    onClick={(e) => { if (suppress.current) { e.preventDefault(); return; } onTap(b); }}
    aria-label={`${b.name}${status ? `: ${status}` : ""}${badge ? `, ${badge} new` : ""}`}>
    <span className="wm-art" style={{ height: w * ratio }}>
      {art ? <img src={art} alt="" draggable={false} onLoad={(e) => { const i = e.currentTarget; if (i.naturalWidth) setRatio(i.naturalHeight / i.naturalWidth); }} /> : shape.svg}
      {badge > 0 && <b className="wm-badge">{badge}</b>}
    </span>
    <span className="wm-plate"><strong>{b.name}</strong>{status && <small>{status}</small>}</span>
  </button>;
}

export function WorldMap({ profile, friendBadge = 0, onOpen }) {
  const world = useWorldLayout();
  const mapArt = useArtUrl("scene", "world");
  const viewRef = useRef(null);
  const layerRef = useRef(null);
  const [size, setSize] = useState({ w: 390, h: 800 });
  const cam = useRef(null);
  const drag = useRef(null);
  const suppress = useRef(false);
  const anim = useRef(0);
  const [nearTop, setNearTop] = useState(false);

  // A little wider than the phone, so the world can also be nudged sideways; centred on wide screens.
  const scale = clamp(size.w * 1.12, 340, 1000) / world.width;
  const worldW = world.width * scale;
  const worldH = world.height * scale;
  const minX = Math.min(0, size.w - worldW); // negative or 0
  // The map can be pulled a little past each end: the top bar must not hide the Tower's spire,
  // and the Arena's name plate must clear the bottom edge.
  const maxY = 150, minY = Math.min(0, size.h - worldH - 70);

  const apply = useCallback((x, y) => {
    const cx = worldW <= size.w ? (size.w - worldW) / 2 : clamp(x, minX, 0);
    const cy = clamp(y, minY, maxY);
    cam.current = { x: cx, y: cy };
    if (layerRef.current) layerRef.current.style.transform = `translate3d(${cx}px,${cy}px,0)`;
    setNearTop(cy > minY + (worldH - size.h) * 0.6);
    return cam.current;
  }, [worldW, size.w, size.h, minX, minY, worldH]);

  useLayoutEffect(() => {
    const el = viewRef.current;
    if (!el) return undefined;
    const measure = () => setSize({ w: el.clientWidth, h: el.clientHeight });
    measure();
    const ro = new ResizeObserver(measure);
    ro.observe(el);
    return () => ro.disconnect();
  }, []);

  // Start where the player left off, or at the bottom of the world (the Arena and village).
  useLayoutEffect(() => {
    let saved = null;
    try { saved = JSON.parse(sessionStorage.getItem(CAMERA_KEY) || "null"); } catch { /* private mode */ }
    if (cam.current) apply(cam.current.x, cam.current.y);
    else if (saved && typeof saved.fy === "number") apply((worldW - size.w) / -2, -saved.fy * worldH);
    else apply((worldW - size.w) / -2, minY);
  }, [apply, worldW, worldH, size.w, minY]);

  const remember = () => { try { sessionStorage.setItem(CAMERA_KEY, JSON.stringify({ fy: -cam.current.y / worldH })); } catch { /* ignore */ } };

  const glideTo = useCallback((tx, ty) => {
    cancelAnimationFrame(anim.current);
    const from = { ...cam.current };
    const start = performance.now();
    const step = (now) => {
      const t = Math.min(1, (now - start) / 650);
      const e = 1 - Math.pow(1 - t, 3);
      apply(from.x + (tx - from.x) * e, from.y + (ty - from.y) * e);
      if (t < 1) anim.current = requestAnimationFrame(step); else remember();
    };
    anim.current = requestAnimationFrame(step);
  }, [apply]); // eslint-disable-line react-hooks/exhaustive-deps

  function onPointerDown(e) {
    if (e.button !== undefined && e.button !== 0) return;
    cancelAnimationFrame(anim.current);
    drag.current = { id: e.pointerId, sx: e.clientX, sy: e.clientY, cx: cam.current.x, cy: cam.current.y, lx: e.clientX, ly: e.clientY, lt: performance.now(), vx: 0, vy: 0, moved: false };
    suppress.current = false;
  }
  function onPointerMove(e) {
    const d = drag.current;
    if (!d || d.id !== e.pointerId) return;
    const dx = e.clientX - d.sx, dy = e.clientY - d.sy;
    if (!d.moved && Math.hypot(dx, dy) > 8) {
      d.moved = true;
      suppress.current = true;
      try { viewRef.current.setPointerCapture(e.pointerId); } catch { /* ignore */ }
    }
    if (!d.moved) return;
    const now = performance.now();
    const dt = Math.max(1, now - d.lt);
    d.vx = (e.clientX - d.lx) / dt; d.vy = (e.clientY - d.ly) / dt;
    d.lx = e.clientX; d.ly = e.clientY; d.lt = now;
    apply(d.cx + dx, d.cy + dy);
  }
  function onPointerUp(e) {
    const d = drag.current;
    if (!d || d.id !== e.pointerId) return;
    drag.current = null;
    if (!d.moved) return;
    // A flick keeps the world gliding for a moment.
    let vx = d.vx * 16, vy = d.vy * 16;
    const coast = () => {
      vx *= 0.93; vy *= 0.93;
      apply(cam.current.x + vx, cam.current.y + vy);
      if (Math.abs(vx) + Math.abs(vy) > 0.4) anim.current = requestAnimationFrame(coast); else remember();
    };
    anim.current = requestAnimationFrame(coast);
    // The click that ends a drag must not open a building.
    setTimeout(() => { suppress.current = false; }, 60);
  }

  // The mouse wheel and the arrow keys move the world too.
  useEffect(() => {
    const el = viewRef.current;
    if (!el) return undefined;
    const onWheel = (e) => { e.preventDefault(); cancelAnimationFrame(anim.current); apply(cam.current.x - e.deltaX, cam.current.y - e.deltaY); remember(); };
    el.addEventListener("wheel", onWheel, { passive: false });
    return () => el.removeEventListener("wheel", onWheel);
  }, [apply]); // eslint-disable-line react-hooks/exhaustive-deps
  function onKeyDown(e) {
    const step = { ArrowUp: [0, 120], ArrowDown: [0, -120], ArrowLeft: [120, 0], ArrowRight: [-120, 0] }[e.key];
    if (step && e.target === viewRef.current) { e.preventDefault(); glideTo(cam.current.x + step[0], cam.current.y + step[1]); }
  }
  // Tabbing to a building brings it into view.
  function onFocus(e) {
    const btn = e.target.closest?.(".wm-building");
    if (!btn) return;
    const b = world.buildings.find((x) => btn.classList.contains(`wm-${x.key}`));
    if (b) glideTo((size.w / 2) - b.x * scale, (size.h * 0.6) - b.y * scale);
  }

  const tower = world.buildings.find((b) => b.key === "tower");
  const status = {
    tower: "Climb the floors",
    arena: "Tap to battle",
    hall: profile ? `${profile.leagueName} · ${profile.points}/${profile.pointsPerLeague}` : "",
    forge: "Craft gear",
    market: "Gear and talismans",
    tavern: friendBadge > 0 ? "Someone is waiting" : "Friends",
    quests: "Daily quests",
    library: "Rules and spells",
    shrine: "Story",
    armory: profile?.className || "Your gear"
  };

  return <div ref={viewRef} className="wm-view" tabIndex={0} aria-label="Your world. Drag to look around; tap a building to go there."
    onPointerDown={onPointerDown} onPointerMove={onPointerMove} onPointerUp={onPointerUp} onPointerCancel={onPointerUp} onKeyDown={onKeyDown} onFocus={onFocus}>
    <div ref={layerRef} className="wm-layer" style={{ width: worldW, height: worldH, backgroundImage: mapArt ? `url("${mapArt}")` : undefined }}>
      {!mapArt && <WorldBackdrop />}
      {world.buildings.map((b) => <Building key={b.key} b={b} scale={scale} suppress={suppress}
        status={status[b.key]} badge={b.key === "tavern" ? friendBadge : 0} highlight={b.key === "arena" || b.key === "tower"}
        onTap={(x) => onOpen(x.opens)} />)}
    </div>
    {tower && <button type="button" className="wm-jump" onClick={() => (nearTop ? glideTo(cam.current.x, minY) : glideTo(cam.current.x, -(tower.y * scale - size.h * 0.62)))}>
      {nearTop ? "↓ Village" : "↑ The Tower"}
    </button>}
  </div>;
}

// The drawn world: night sky and mountains at the top where the Tower stands, a winding road down to the village.
function WorldBackdrop() {
  return <div className="wm-backdrop" aria-hidden="true">
    <div className="wm-sky" />
    <svg className="wm-hills" viewBox="0 0 1000 2600" preserveAspectRatio="none">
      <path d="M0 980L120 760 230 860 360 620 500 420 640 640 760 540 880 780 1000 700V2600H0z" fill="#161b22" />
      <path d="M0 1260L160 1060 330 1180 520 1000 700 1160 860 1040 1000 1180V2600H0z" fill="#1a1f27" />
      <path d="M0 1880L200 1760 420 1840 640 1720 840 1820 1000 1760V2600H0z" fill="#1d232c" />
      <path d="M500 2560C470 2380 560 2260 500 2160S380 1960 500 1840 640 1600 500 1480 360 1300 500 1180 640 1000 500 860" fill="none" stroke="#3a434f" strokeWidth="34" strokeLinecap="round" />
      <path d="M500 2560C470 2380 560 2260 500 2160S380 1960 500 1840 640 1600 500 1480 360 1300 500 1180 640 1000 500 860" fill="none" stroke="#4a5462" strokeWidth="3" strokeDasharray="14 18" />
    </svg>
    <span className="wm-stars" />
  </div>;
}
