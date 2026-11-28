// Talking to the game server, plus the small shared stores (maintenance, waking server, friends, profile opener).

import { useEffect, useState } from "react";

export const screens = {
  auth: "auth",
  classes: "classes",
  home: "home",
  arena: "arena",
  match: "match",
  league: "league",
  combat: "combat",
  realm: "realm",
  build: "build",
  gauntlet: "gauntlet"
};

// Maintenance mode and the warning banner, checked every minute (also before signing in).
export const maintenanceListeners = new Set();

export let maintenanceState = { maintenance: false, message: null, backAtUtc: null, notice: null };

export function setMaintenanceState(value) { maintenanceState = value; maintenanceListeners.forEach((listener) => listener(value)); }

export function useMaintenanceState() {
  const [value, setValue] = useState(maintenanceState);
  useEffect(() => { maintenanceListeners.add(setValue); return () => maintenanceListeners.delete(setValue); }, []);
  return value;
}

export async function checkStatus() {
  try {
    const response = await fetch("/api/v1/status");
    if (response.ok) setMaintenanceState(await response.json());
  } catch { /* offline: the next check will try again */ }
}

export function localTime(value) {
  if (!value) return null;
  const date = new Date(value.endsWith?.("Z") || value.includes?.("+") ? value : `${value}Z`);
  return date.toLocaleString([], { weekday: "short", hour: "2-digit", minute: "2-digit" });
}

// The free game server sleeps when nobody plays and takes about a minute to wake.
// While it wakes, the host answers with a gateway error, so reads are retried and a notice is shown.
export const wakeListeners = new Set();

export function setWaking(value) { wakeListeners.forEach((listener) => listener(value)); }

export const WAKE_STATUSES = new Set([502, 503, 504]);

export async function request(path, options = {}, token) {
  const method = (options.method || "GET").toUpperCase();
  const retry = method === "GET";
  const started = Date.now();
  let response;
  for (;;) {
    try {
      response = await fetch(`/api/v1${path}`, {
        ...options,
        headers: {
          "Content-Type": "application/json",
          ...(token ? { Authorization: `Bearer ${token}` } : {}),
          // Tells the server this tab is on screen, so it does not send push notifications for things the player can see.
          ...(typeof document !== "undefined" && document.visibilityState === "visible" ? { "X-App-Visible": "1" } : {}),
          ...(options.headers || {})
        }
      });
    } catch (networkError) {
      response = null;
    }
    // Maintenance also answers 503, but it is on purpose: show the maintenance screen instead of waiting.
    if (response?.status === 503) {
      const body = await response.clone().json().catch(() => null);
      if (body?.error?.code === "maintenance") {
        setWaking(false);
        setMaintenanceState({ ...maintenanceState, maintenance: true, message: body.error.message, backAtUtc: body.error.backAtUtc });
        const error = new Error(body.error.message || "The game is down for maintenance.");
        error.status = 503; error.code = "maintenance";
        throw error;
      }
    }
    const sleeping = !response || WAKE_STATUSES.has(response.status);
    if (!sleeping || !retry || Date.now() - started > 90000) break;
    setWaking(true);
    await new Promise((resolve) => setTimeout(resolve, 3000));
  }
  setWaking(false);
  if (!response) throw new Error("Could not reach the game server. Check your connection and try again.");
  const data = await response.json().catch(() => ({}));
  // A signed-in request was refused: the login expired or was ended elsewhere (new password, ban, sign-out).
  if (response.status === 401 && token) window.dispatchEvent(new CustomEvent("rune-session-ended", { detail: token }));
  if (!response.ok) {
    const error = new Error(data.error?.message || (WAKE_STATUSES.has(response.status) ? "The game server is starting up. Try again in a moment." : "Request failed."));
    error.status = response.status;
    throw error;
  }
  return data;
}

// Any screen can hand the game a fresh login token (after a password change, for example).
export function announceToken(token) { if (token) window.dispatchEvent(new CustomEvent("rune-token", { detail: token })); }

// Any screen can open the profile panel: openProfile() for your own, openProfile("name") for another player.
export const profileOpeners = new Set();

export function openProfile(username = null) { profileOpeners.forEach((open) => open({ username })); }

// Friend requests and duel invites, checked in the background so the badge and invite banner stay current.
export const friendListeners = new Set();

export let friendState = { requests: 0, invites: [] };

export function setFriendState(value) { friendState = value; friendListeners.forEach((listener) => listener(value)); }

export function useFriendState() {
  const [value, setValue] = useState(friendState);
  useEffect(() => { friendListeners.add(setValue); return () => friendListeners.delete(setValue); }, []);
  return value;
}
