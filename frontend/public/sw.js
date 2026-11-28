// Rune Duel service worker: keeps the game's shell and artwork on the device so it opens without a network,
// and shows push notifications. Game data (/api/) is never cached: a duel must always come from the server.
// Raise VERSION when this file's caching changes, so old caches are cleared.
const VERSION = "v1";
const SHELL = `rune-shell-${VERSION}`;
const STATIC = `rune-static-${VERSION}`;
const ART = `rune-art-${VERSION}`;
const PRECACHE = ["/", "/offline.html", "/manifest.webmanifest", "/icons/icon-192.png", "/icons/icon.svg", "/icons/badge-96.png"];
// Artwork and fonts can change without a new file name, so they are served from the cache and refreshed behind the scenes.
const ART_PATHS = ["/fonts/", "/characters/", "/scenes/", "/icons/"];
const MAX_STATIC = 200;

self.addEventListener("install", (event) => {
  event.waitUntil(caches.open(SHELL).then((cache) => cache.addAll(PRECACHE)).then(() => self.skipWaiting()));
});

self.addEventListener("activate", (event) => {
  event.waitUntil((async () => {
    const keep = new Set([SHELL, STATIC, ART]);
    for (const key of await caches.keys()) if (!keep.has(key)) await caches.delete(key);
    await self.clients.claim();
  })());
});

self.addEventListener("fetch", (event) => {
  const request = event.request;
  if (request.method !== "GET") return;
  const url = new URL(request.url);
  if (url.origin !== self.location.origin || url.pathname.startsWith("/api/")) return;

  if (request.mode === "navigate") {
    // The page: always try the network first so a new release shows at once; offline, use the last copy.
    event.respondWith(fromNetworkOrShell(request, url));
    return;
  }
  // Built files have the content hash in their name, so a cached copy is always right.
  if (url.pathname.startsWith("/_next/static/")) {
    event.respondWith(cacheFirst(request));
    return;
  }
  if (ART_PATHS.some((path) => url.pathname.startsWith(path)) || /\.(png|jpe?g|webp|svg|woff2?)$/.test(url.pathname)) {
    event.respondWith(staleWhileRevalidate(request));
  }
});

async function fromNetworkOrShell(request, url) {
  try {
    const response = await fetch(request);
    if (response.ok && url.pathname === "/") (await caches.open(SHELL)).put("/", response.clone());
    return response;
  } catch {
    const shell = await caches.open(SHELL);
    return (await shell.match(url.pathname === "/" ? "/" : request)) || (await shell.match("/")) || (await shell.match("/offline.html")) || Response.error();
  }
}

async function cacheFirst(request) {
  const cache = await caches.open(STATIC);
  const cached = await cache.match(request);
  if (cached) return cached;
  const response = await fetch(request);
  if (response.ok) {
    await cache.put(request, response.clone());
    const keys = await cache.keys();
    for (const old of keys.slice(0, Math.max(0, keys.length - MAX_STATIC))) await cache.delete(old);
  }
  return response;
}

async function staleWhileRevalidate(request) {
  const cache = await caches.open(ART);
  const cached = await cache.match(request);
  const fresh = fetch(request).then((response) => {
    if (response.ok) cache.put(request, response.clone());
    return response;
  }).catch(() => cached || Response.error());
  return cached || fresh;
}

/* ---------- push notifications ---------- */

self.addEventListener("push", (event) => {
  let data = {};
  try { data = event.data ? event.data.json() : {}; } catch { data = { title: "Rune Duel", body: event.data?.text() }; }
  event.waitUntil((async () => {
    // A player already looking at the game does not need a buzz; the game shows the news itself.
    const windows = await self.clients.matchAll({ type: "window", includeUncontrolled: true });
    if (windows.some((client) => client.visibilityState === "visible" && client.focused)) return;
    await self.registration.showNotification(data.title || "Rune Duel", {
      body: data.body || "",
      tag: data.tag || data.kind || "rune-duel",
      renotify: true,
      icon: "/icons/icon-192.png",
      badge: "/icons/badge-96.png",
      data: { url: data.url || "/" }
    });
  })());
});

self.addEventListener("notificationclick", (event) => {
  event.notification.close();
  const target = new URL(event.notification.data?.url || "/", self.location.origin).href;
  event.waitUntil((async () => {
    // Bring back an open game tab if there is one; it picks up the duel or match by itself.
    const windows = await self.clients.matchAll({ type: "window", includeUncontrolled: true });
    const open = windows.find((client) => new URL(client.url).origin === self.location.origin);
    if (open) return open.focus();
    return self.clients.openWindow(target);
  })());
});
