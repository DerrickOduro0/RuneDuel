// The live connection to the game server. The server pushes a small "changed" hint ({ kind, matchId }) the moment a
// duel, a search or a friend code changes, and the screen that cares reads the new state over REST as before.
// Kinds: "combat" (a duel's table), "matchmaking" (a search found, accepted or lost its match), "challenge" (a friend
// took this player's code; matchId is the duel), and "resync" (sent here after reconnecting, since pushes may be missed).
//
// While connected, polling only runs as a slow safety net. If the connection drops, pollEvery goes back to its fast rate.

import { HubConnectionBuilder, HubConnectionState, LogLevel } from "@microsoft/signalr";
import { useEffect, useRef, useState } from "react";

// REST calls go through the front end's own proxy, which cannot carry a WebSocket, so the hub is reached directly.
const HUB_URL = process.env.NEXT_PUBLIC_HUB_URL || "";

const changeListeners = new Set();
const stateListeners = new Set();
let connection = null;
let currentToken = null;
let connected = false;
let retryTimer = null;

function setConnected(value) {
  if (connected === value) return;
  connected = value;
  stateListeners.forEach((listener) => listener(value));
}

function emit(change) {
  changeListeners.forEach((listener) => { try { listener(change); } catch { /* one screen's error must not stop the others */ } });
}

function scheduleRetry() {
  clearTimeout(retryTimer);
  // The built-in reconnect gave up (the server was asleep or restarting). Keep trying now and then; polling covers the gap.
  retryTimer = setTimeout(() => { if (currentToken) open(); }, 30000);
}

async function open() {
  if (!HUB_URL || !currentToken || typeof window === "undefined") return;
  if (connection && connection.state !== HubConnectionState.Disconnected) return;
  const hub = new HubConnectionBuilder()
    // The token is read on every (re)connect, so a refreshed login is picked up. No cookies are sent.
    .withUrl(HUB_URL, { accessTokenFactory: () => currentToken, withCredentials: false })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 20000])
    .configureLogging(LogLevel.None)
    .build();
  hub.on("changed", (change) => emit(change || {}));
  hub.onreconnecting(() => setConnected(false));
  hub.onreconnected(() => { setConnected(true); emit({ kind: "resync" }); });
  hub.onclose(() => { setConnected(false); if (connection === hub) scheduleRetry(); });
  connection = hub;
  try {
    await hub.start();
    if (connection !== hub) { hub.stop(); return; }
    setConnected(true);
    // Anything that changed while there was no connection.
    emit({ kind: "resync" });
  } catch {
    if (connection === hub) { setConnected(false); scheduleRetry(); }
  }
}

// Opens the connection for this login, or swaps in a fresh token. Passing null closes it (signed out).
export function setLiveToken(token) {
  if (token === currentToken) return;
  const hadToken = Boolean(currentToken);
  currentToken = token || null;
  if (!currentToken) { stopLive(); return; }
  // A refreshed token for the same open connection is simply used on the next reconnect.
  if (!hadToken || !connection) open();
}

export function stopLive() {
  clearTimeout(retryTimer);
  currentToken = null;
  const hub = connection;
  connection = null;
  setConnected(false);
  if (hub) hub.stop().catch(() => {});
}

export function isLive() { return connected; }

// Listens for "changed" hints. Returns the function that stops listening.
export function onLiveChange(listener) {
  changeListeners.add(listener);
  return () => changeListeners.delete(listener);
}

// True while the live connection is up.
export function useLive() {
  const [value, setValue] = useState(connected);
  useEffect(() => { setValue(connected); stateListeners.add(setValue); return () => stateListeners.delete(setValue); }, []);
  return value;
}

// Runs handler(change) for each hint, always with the latest handler, without resubscribing every render.
export function useLiveChange(handler) {
  const latest = useRef(handler);
  latest.current = handler;
  useEffect(() => onLiveChange((change) => latest.current(change)), []);
}

// A setInterval that runs every fastMs without a live connection and every slowMs with one.
// It returns a normal interval id, so clearInterval stops it.
export function pollEvery(fn, fastMs, slowMs) {
  let last = Date.now();
  return setInterval(() => {
    const now = Date.now();
    if (connected && now - last < slowMs) return;
    last = now;
    fn();
  }, fastMs);
}
