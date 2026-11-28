// Installing the game as an app (service worker), the offline screen, and push notifications on this device.

import { useEffect, useState } from "react";
import { request } from "./api";

// The service worker caches the game's shell for offline starts. It is left out of `next dev`, where its cache would
// keep serving stale development files; `next build && next start` (or the hosted site) runs it.
export function registerServiceWorker() {
  if (process.env.NODE_ENV !== "production" || typeof navigator === "undefined" || !("serviceWorker" in navigator)) return;
  navigator.serviceWorker.register("/sw.js", { scope: "/", updateViaCache: "none" }).catch(() => { /* the game works without it */ });
}

// True while the device has no network. The browser's own flag can lag on flaky Wi-Fi, but it is right for real outages.
export function useOffline() {
  const [offline, setOffline] = useState(false);
  useEffect(() => {
    const update = () => setOffline(!navigator.onLine);
    update();
    window.addEventListener("online", update);
    window.addEventListener("offline", update);
    return () => { window.removeEventListener("online", update); window.removeEventListener("offline", update); };
  }, []);
  return offline;
}

export function OfflineScreen() {
  return <div className="maintenance-screen offline-screen" role="alert">
    <div className="maintenance-card">
      <div className="rune-crest" aria-hidden="true">ᚱ</div>
      <h1>You're offline</h1>
      <p>Rune Duel needs a connection to reach the arena. Your duel is safe on the server.</p>
      <p className="muted">The game reconnects by itself as soon as your network is back.</p>
      <div className="actions"><button onClick={() => window.location.reload()}>Try again</button></div>
    </div>
  </div>;
}

/* ---------- push notifications ---------- */

// What this browser can do: "unsupported", "ios-install" (iPhone/iPad must add the game to the Home Screen first),
// "denied" (blocked in the browser's settings), or "ready".
export function pushSupport() {
  if (typeof window === "undefined") return "unsupported";
  const ios = /iPad|iPhone|iPod/.test(navigator.userAgent);
  const installed = window.matchMedia?.("(display-mode: standalone)").matches || navigator.standalone;
  if (!("serviceWorker" in navigator) || !("PushManager" in window) || !("Notification" in window)) return ios && !installed ? "ios-install" : "unsupported";
  if (Notification.permission === "denied") return "denied";
  return "ready";
}

async function registration() {
  if (!("serviceWorker" in navigator)) return null;
  // In development the worker is not registered on load; register it here so notifications can still be tried.
  return (await navigator.serviceWorker.getRegistration("/")) || navigator.serviceWorker.register("/sw.js", { scope: "/", updateViaCache: "none" });
}

export async function currentSubscription() {
  try { return (await (await registration())?.pushManager.getSubscription()) || null; } catch { return null; }
}

function keyBytes(base64) {
  const padded = (base64 + "=".repeat((4 - (base64.length % 4)) % 4)).replace(/-/g, "+").replace(/_/g, "/");
  return Uint8Array.from(atob(padded), (c) => c.charCodeAt(0));
}

// Called from the settings button only: browsers expect the permission prompt to follow a click.
export async function enablePush(token) {
  const info = await request("/me/push", {}, token);
  if (!info.configured || !info.publicKey) throw new Error("Notifications are not set up on this server yet.");
  const permission = await Notification.requestPermission();
  if (permission !== "granted") throw new Error(permission === "denied" ? "Notifications are blocked. Allow them for this site in your browser settings." : "Notifications were not turned on.");
  const reg = await registration();
  await navigator.serviceWorker.ready;
  let sub = await reg.pushManager.getSubscription();
  if (!sub) sub = await reg.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: keyBytes(info.publicKey) });
  return request("/me/push", { method: "POST", body: JSON.stringify(sub.toJSON()) }, token);
}

export async function disablePush(token) {
  const sub = await currentSubscription();
  if (sub) {
    await request("/me/push", { method: "DELETE", body: JSON.stringify({ endpoint: sub.endpoint }) }, token).catch(() => {});
    await sub.unsubscribe().catch(() => {});
  }
}

// After signing in: if this device already has notifications on, make sure the server has it for this player.
export async function syncPush(token) {
  if (pushSupport() !== "ready" || Notification.permission !== "granted") return;
  const sub = await currentSubscription();
  if (sub) await request("/me/push", { method: "POST", body: JSON.stringify(sub.toJSON()) }, token).catch(() => {});
}

// Signing out stops this device getting the old account's notifications.
export const signOutPush = disablePush;

const KINDS = [
  ["pushTurn", "Your turn", "When your opponent declares and you are away from the duel."],
  ["pushMatchFound", "Match found", "When the queue pairs you while the game is in the background."],
  ["pushChallenge", "Duel invites", "When a friend challenges you."],
  ["pushTimer", "Turn timer warning", "When the timer is about to forfeit your duel."]
];

export function NotificationSettings({ token, settings, onChange }) {
  const [support, setSupport] = useState("unsupported");
  const [on, setOn] = useState(false);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState("");
  useEffect(() => {
    setSupport(pushSupport());
    if (pushSupport() === "ready" && Notification.permission === "granted") currentSubscription().then((sub) => setOn(Boolean(sub)));
  }, []);

  async function toggle() {
    setBusy(true); setMessage("");
    try {
      if (on) { await disablePush(token); setOn(false); }
      else { await enablePush(token); setOn(true); setMessage("Notifications are on for this device."); }
    } catch (error) {
      setMessage(error.message || "Could not change notifications.");
      setSupport(pushSupport());
    } finally { setBusy(false); }
  }

  const note = {
    unsupported: "This browser cannot show notifications.",
    "ios-install": "On iPhone and iPad, add Rune Duel to your Home Screen (Share › Add to Home Screen), then turn notifications on there.",
    denied: "Notifications are blocked for this site. Allow them in your browser's site settings, then come back."
  }[support];

  return <section className="settings-group">
    <h3>Notifications</h3>
    {note ? <p className="settings-foot">{note}</p> : <div className="settings-actions">
      <button className={on ? "secondary" : ""} onClick={toggle} disabled={busy}>{busy ? "Working…" : on ? "Turn off on this device" : "Turn on notifications"}</button>
    </div>}
    {message && <p className="settings-foot" role="status">{message}</p>}
    {KINDS.map(([key, title, help]) => <label className="switch-row" key={key}>
      <span><strong>{title}</strong><small>{help}</small></span>
      <input type="checkbox" role="switch" checked={settings[key] !== false} onChange={(event) => onChange({ ...settings, [key]: event.target.checked })} />
      <i className="switch" aria-hidden="true" />
    </label>)}
  </section>;
}
