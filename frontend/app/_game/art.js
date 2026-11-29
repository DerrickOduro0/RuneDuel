// Pictures uploaded on the admin page (Pictures tab) for anything in the game: materials, talismans, classes,
// Shades, Gauntlet floors, modes, league crests, quests, currencies and screen backgrounds.
// Loaded once per page from /api/v1/art as { kind: { key: url } }. Anything without a picture keeps its symbol.

import { useEffect, useSyncExternalStore } from "react";
import "../art.css";

let art = null;
let loading = null;
const listeners = new Set();

function load() {
  if (loading) return loading;
  loading = fetch("/api/v1/art")
    .then((r) => (r.ok ? r.json() : {}))
    .catch(() => ({}))
    .then((data) => { art = data || {}; listeners.forEach((l) => l()); });
  return loading;
}

function subscribe(listener) {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

// Every picture, or null until they have loaded.
export function useArt() {
  const value = useSyncExternalStore(subscribe, () => art, () => null);
  useEffect(() => { load(); }, []);
  return value;
}

// The picture for one thing, or "" when there is none (yet).
export function useArtUrl(kind, key) {
  const all = useArt();
  return (key !== undefined && key !== null && all?.[kind]?.[String(key)]) || "";
}

export const slug = (value) => String(value || "").trim().toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "");

// The uploaded picture for kind/key, or the fallback (usually the thing's symbol) when there is none.
export function ArtPic({ kind, k, fallback, className = "", alt = "" }) {
  const src = useArtUrl(kind, k);
  if (!src) return fallback ?? null;
  return <img className={`art-pic ${className}`} src={src} alt={alt} draggable={false} loading="lazy" />;
}

// A style that puts an uploaded background behind a screen, keeping the screen's own background otherwise.
export function useSceneStyle(key, shade = "linear-gradient(180deg,#060a1466,#060a14cc)") {
  const src = useArtUrl("scene", key);
  // A CSS variable, because the screens set their default background with !important (see art.css).
  return src ? { "--scene-bg": `${shade},url("${src}")` } : undefined;
}
