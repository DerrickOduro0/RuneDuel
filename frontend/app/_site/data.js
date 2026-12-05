// Game text for the public pages (how to play, classes, runes) that search engines read.
// Read from the game server, so admin edits show up within the hour. If the server is asleep or down,
// a saved copy (snapshot.json) is used instead, so the pages are never empty.
import snapshot from "./snapshot.json";

const apiUrl = (process.env.API_URL || "http://127.0.0.1:5187").replace(/\/+$/, "");

// The game's public address, for links in the sitemap and in search results.
// Set NEXT_PUBLIC_SITE_URL (for example https://runeduel.com); on Vercel the project's main address is used otherwise.
export const SITE_URL = (process.env.NEXT_PUBLIC_SITE_URL
  || (process.env.VERCEL_PROJECT_PRODUCTION_URL ? `https://${process.env.VERCEL_PROJECT_PRODUCTION_URL}` : "http://localhost:3000")).replace(/\/+$/, "");

export const SITE_DESCRIPTION = "Rune Duel is a free online 1v1 mage duel game. Pick a class, roll rune dice like Dagaz, Kenaz and Isa, outguess your rival with Break, Flow and Bind, and climb ten leagues to the Hall of Fame.";

export async function getContent() {
  try {
    const response = await fetch(`${apiUrl}/api/v1/content`, { next: { revalidate: 3600 }, signal: AbortSignal.timeout(8000) });
    if (!response.ok) throw new Error(String(response.status));
    const live = await response.json();
    if (!live?.codex?.runes?.length) throw new Error("no runes");
    return live;
  } catch {
    return snapshot;
  }
}

export const slug = (name) => String(name).toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/(^-|-$)/g, "");

export async function getRunes() {
  const content = await getContent();
  return content.codex.runes;
}

export async function getClasses() {
  const content = await getContent();
  const guides = Object.fromEntries((content.codex.classes || []).map((c) => [c.name, c]));
  return content.classes.map((c) => ({ ...c, guide: guides[c.name]?.guide || "", runeDetails: content.codex.runes.filter((r) => r.className === c.name) }));
}
