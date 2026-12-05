"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import "./admin.css";
import { ImageCropper, shapeFor } from "./cropper";

// The admin page. Only accounts marked as admin on the server can load or change anything here;
// the server checks every request, so this page cannot be used by anyone else.

async function call(path, options = {}) {
  const token = typeof window !== "undefined" ? window.localStorage.getItem("runeToken") : null;
  const isForm = options.body instanceof FormData;
  const response = await fetch(`/api/v1${path}`, {
    ...options,
    headers: {
      ...(isForm ? {} : { "Content-Type": "application/json" }),
      ...(token ? { Authorization: `Bearer ${token}` } : {})
    }
  });
  const data = await response.json().catch(() => ({}));
  if (!response.ok) {
    const error = new Error(data.error?.message || (response.status >= 502 ? "The game server is waking up. Try again in a moment." : `Request failed (${response.status}).`));
    error.status = response.status;
    throw error;
  }
  return data;
}

const TABS = [
  ["overview", "Overview"], ["maintenance", "Maintenance"], ["players", "Players"], ["reports", "Reports"], ["matches", "Matches"], ["world", "World"], ["tower", "Tower"], ["art", "Pictures"], ["items", "Items"], ["talismans", "Talismans"], ["forge", "Forge"],
  ["attributes", "Attributes"], ["settings", "Game settings"], ["announce", "Announce"]
];
const STATS = ["power", "guard", "vigor", "focus", "grit", "edge", "pierce", "insight", "resolve"];
const RARITIES = ["common", "rare", "epic"];

function ago(value) {
  if (!value) return "never";
  const seconds = (Date.now() - new Date(value.endsWith?.("Z") ? value : value + "Z").getTime()) / 1000;
  if (seconds < 60) return "just now";
  if (seconds < 3600) return `${Math.floor(seconds / 60)} min ago`;
  if (seconds < 86400) return `${Math.floor(seconds / 3600)} h ago`;
  if (seconds < 86400 * 30) return `${Math.floor(seconds / 86400)} d ago`;
  return new Date(value).toLocaleDateString();
}
function date(value) {
  if (!value) return "—";
  return new Date(value.endsWith?.("Z") ? value : value + "Z").toLocaleString([], { dateStyle: "medium", timeStyle: "short" });
}
const pct = (v) => (v === null || v === undefined ? "—" : `${v}%`);

export default function AdminPage() {
  const [state, setState] = useState("loading"); // loading | denied | ready
  const [me, setMe] = useState(null);
  const [tab, setTab] = useState("overview");
  const [toast, setToast] = useState(null);
  const [openPlayer, setOpenPlayer] = useState(null);
  const [openMatch, setOpenMatch] = useState(null);
  const [maintenanceOn, setMaintenanceOn] = useState(false);

  useEffect(() => {
    call("/me").then((profile) => {
      setMe(profile);
      setState(profile.isAdmin ? "ready" : "denied");
      if (profile.isAdmin) call("/admin/maintenance").then((m) => setMaintenanceOn(m.on)).catch(() => {});
    }).catch(() => setState("denied"));
  }, []);

  function notify(text, bad = false) {
    const id = Date.now();
    setToast({ text, bad, id });
    setTimeout(() => setToast((t) => (t && t.id === id ? null : t)), 3200);
  }

  if (state === "loading") return <main className="adm adm-center"><p>Checking your access…</p></main>;
  if (state === "denied") return <main className="adm adm-center">
    <div className="adm-denied"><h1>Admins only</h1><p>Sign in to the game with an admin account first, then open this page again.</p><a href="/">Back to the game</a></div>
  </main>;

  const shared = { notify, onPlayer: setOpenPlayer, onMatch: setOpenMatch };
  return <main className="adm">
    <header className="adm-top">
      <div><span className="adm-eyebrow">RUNE DUEL</span><h1>Admin</h1></div>
      {maintenanceOn && <button className="adm-maint-pill" onClick={() => setTab("maintenance")}>Maintenance is ON</button>}
      <span className="adm-who">Signed in as <b>{me.username}</b> · <a href="/">Back to the game</a></span>
    </header>
    <nav className="adm-tabs">{TABS.map(([key, label]) => <button key={key} className={tab === key ? "on" : ""} onClick={() => setTab(key)}>{label}</button>)}</nav>
    <section className="adm-body">
      {tab === "overview" && <Overview {...shared} />}
      {tab === "maintenance" && <MaintenanceTab {...shared} onState={setMaintenanceOn} />}
      {tab === "players" && <Players {...shared} />}
      {tab === "reports" && <Reports {...shared} />}
      {tab === "matches" && <Matches {...shared} />}
      {tab === "world" && <WorldAdmin {...shared} />}
      {tab === "tower" && <TowerAdmin {...shared} />}
      {tab === "art" && <Art {...shared} />}
      {tab === "items" && <Items {...shared} />}
      {tab === "talismans" && <Talismans {...shared} />}
      {tab === "forge" && <ForgeAdmin {...shared} />}
      {tab === "attributes" && <Attributes {...shared} />}
      {tab === "settings" && <Settings {...shared} />}
      {tab === "announce" && <Announce {...shared} />}
    </section>
    {openPlayer && <PlayerDetail id={openPlayer} me={me} {...shared} onClose={() => setOpenPlayer(null)} />}
    {openMatch && <MatchDetail id={openMatch} {...shared} onClose={() => setOpenMatch(null)} />}
    {toast && <div className={`adm-toast ${toast.bad ? "bad" : ""}`} role="status">{toast.text}</div>}
  </main>;
}

function useLoad(path) {
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  const load = () => call(path).then((d) => { setData(d); setError(""); }).catch((e) => setError(e.message));
  useEffect(() => { load(); }, [path]);
  return [data, setData, error, load];
}

/* ---------- Overview ---------- */
function Overview({ onMatch }) {
  const [data, , error, load] = useLoad("/admin/overview");
  const [stats, , statsError, loadStats] = useLoad("/admin/stats");
  if (error || statsError) return <p className="adm-error">{error || statsError}</p>;
  if (!data || !stats) return <p className="adm-muted">Loading…</p>;
  const cards = [
    ["Players", data.players], ["Active today", stats.activeToday], ["Active this week", stats.activeWeek], ["New today", data.newToday],
    ["PvP duels today", data.duelsToday], ["Practice today", data.practiceToday], ["Duels in progress", data.activeDuels], ["Searching now", data.searching],
    ["Coins held", data.coins.toLocaleString()], ["Gems held", data.gems.toLocaleString()], ["Admins", data.admins], ["Banned", data.banned]
  ];
  const peak = Math.max(1, ...stats.days.map((d) => Math.max(d.signups, d.duels)));
  return <>
    <div className="adm-head"><h2>Overview</h2><button className="ghost" onClick={() => { load(); loadStats(); }}>Refresh</button></div>
    <div className="adm-stats">{cards.map(([label, value]) => <div key={label}><b>{value}</b><span>{label}</span></div>)}</div>

    <div className="adm-two">
      <div className="adm-panel">
        <h3>Last 14 days</h3>
        <div className="adm-legend"><span className="k-sign">New players</span><span className="k-duel">PvP duels</span></div>
        <div className="adm-days">{stats.days.map((d) => <div key={d.day} title={`${d.day}: ${d.signups} new, ${d.duels} duels`}>
          <i className="k-sign" style={{ height: `${(d.signups / peak) * 100}%` }} />
          <i className="k-duel" style={{ height: `${(d.duels / peak) * 100}%` }} />
          <small>{d.day.slice(8)}</small>
        </div>)}</div>
      </div>
      <div className="adm-panel">
        <h3>Class balance (finished PvP duels)</h3>
        {stats.classes.length === 0 ? <p className="adm-muted">No finished PvP duels yet.</p> :
          <table className="adm-table flat"><thead><tr><th>Class</th><th>Duels</th><th>Wins</th><th>Draws</th><th>Win rate</th></tr></thead>
            <tbody>{stats.classes.map((c) => <tr key={c.className}><td><b>{c.className}</b></td><td>{c.stats.duels}</td><td>{c.stats.wins}</td><td>{c.stats.draws}</td>
              <td><Bar value={c.stats.winRate} /></td></tr>)}</tbody></table>}
        <p className="adm-hint">Around 50% means balanced. A draw counts as half a win. Mirror matches (same class on both sides) count once for each side.</p>
      </div>
    </div>

    <div className="adm-panel">
      <h3>Latest duels</h3>
      <MatchTable rows={stats.recent} onMatch={onMatch} />
    </div>
  </>;
}

function Bar({ value }) {
  if (value === null || value === undefined) return <span className="adm-muted">—</span>;
  const tone = value > 58 ? "hot" : value < 42 ? "cold" : "ok";
  return <span className={`adm-bar ${tone}`}><i style={{ width: `${value}%` }} /><b>{value}%</b></span>;
}

/* ---------- Maintenance ---------- */
function toLocalInput(value) {
  if (!value) return "";
  const d = new Date(value.endsWith?.("Z") || value.includes?.("+") ? value : value + "Z");
  const pad = (n) => String(n).padStart(2, "0");
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

function MaintenanceTab({ notify, onState }) {
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  const [form, setForm] = useState(null);
  const [busy, setBusy] = useState(false);
  async function load() {
    try {
      const d = await call("/admin/maintenance");
      setData(d); onState(d.on);
      setForm({ message: d.message, backAt: toLocalInput(d.backAtUtc), letDuelsFinish: d.letDuelsFinish, notice: d.notice || "" });
      setError("");
    } catch (e) { setError(e.message); }
  }
  useEffect(() => { load(); const t = setInterval(load, 15000); return () => clearInterval(t); }, []);
  async function save(body, done) {
    setBusy(true);
    try {
      const d = await call("/admin/maintenance", { method: "PUT", body: JSON.stringify(body) });
      setData(d); onState(d.on);
      setForm((f) => ({ ...f, message: d.message, backAt: toLocalInput(d.backAtUtc), letDuelsFinish: d.letDuelsFinish, notice: d.notice || "" }));
      notify(done);
    } catch (e) { notify(e.message, true); }
    setBusy(false);
  }
  const backAtUtc = () => (form.backAt ? new Date(form.backAt).toISOString() : null);
  function turnOn() {
    const who = data.duelsInProgress ? ` ${data.duelsInProgress} duel(s) are in progress; ${form.letDuelsFinish ? "they will be allowed to finish" : "they will be cut off"}.` : "";
    if (!window.confirm(`Turn on maintenance? Players will see the maintenance screen within a minute.${who}`)) return;
    save({ on: true, message: form.message, backAtUtc: backAtUtc(), letDuelsFinish: form.letDuelsFinish, notice: "" }, "Maintenance is on. Admins can still play to test.");
  }
  function turnOff() {
    if (!window.confirm("Turn maintenance off and open the game to everyone?")) return;
    save({ on: false }, "Maintenance is off. The game is open.");
  }
  if (error) return <p className="adm-error">{error}</p>;
  if (!data || !form) return <p className="adm-muted">Loading…</p>;
  return <>
    <div className="adm-head"><h2>Maintenance</h2>
      <p className="adm-muted">Use this while you update the server. Players see a "down for maintenance" screen; admins can still use the whole game so you can test before opening it again. It stays on through restarts and redeploys until you turn it off.</p>
    </div>

    <div className={`adm-maint-state ${data.on ? "on" : "off"}`}>
      <div><b>{data.on ? "Maintenance is ON" : "The game is open"}</b>
        <span>{data.on ? `Since ${date(data.startedAtUtc)}${data.backAtUtc ? ` · players are told it is back ${date(data.backAtUtc)}` : ""}` : "Players can play normally."}</span></div>
      {data.on ? <button disabled={busy} onClick={turnOff}>Turn off and open the game</button> : <button className="danger" disabled={busy} onClick={turnOn}>Turn on maintenance</button>}
    </div>

    <div className="adm-stats small">
      <div><b>{data.onlineNow}</b><span>Players online now</span></div>
      <div><b>{data.duelsInProgress}</b><span>Duels in progress</span></div>
      <div><b>{data.searching}</b><span>Searching for a match</span></div>
    </div>

    <div className="adm-panel">
      <h3>What players see</h3>
      <div className="adm-grid">
        <Field label="Message on the maintenance screen" wide><textarea rows={3} maxLength={300} value={form.message} onChange={(e) => setForm({ ...form, message: e.target.value })} /></Field>
        <Field label="Expected back (your local time, optional)"><input type="datetime-local" value={form.backAt} onChange={(e) => setForm({ ...form, backAt: e.target.value })} /></Field>
        <Field label="Let duels in progress finish"><Toggle value={form.letDuelsFinish} onChange={(v) => setForm({ ...form, letDuelsFinish: v })} /></Field>
      </div>
      <p className="adm-hint">With "let duels finish" on, players already in a duel can play it to the end; nobody can start a new one. Turn it off for updates that change how duels work. Searching players are always taken out of the queue.</p>
      {data.on && <div className="adm-actions"><button disabled={busy} onClick={() => save({ message: form.message, backAtUtc: backAtUtc(), letDuelsFinish: form.letDuelsFinish }, "Saved. Players see the new text within a minute.")}>Save changes</button></div>}
    </div>

    <div className="adm-panel">
      <h3>Warn players first</h3>
      <p className="adm-muted">Shows a banner at the top of the game for everyone, for example "Maintenance at 18:00 for about 15 minutes. Finish your duels." Players see it within a minute.</p>
      <div className="adm-inline wrap">
        <input value={form.notice} maxLength={200} placeholder="Warning text" onChange={(e) => setForm({ ...form, notice: e.target.value })} />
        <button disabled={busy || !form.notice.trim()} onClick={() => save({ notice: form.notice }, "Warning banner is showing.")}>Show warning</button>
        {data.notice && <button className="ghost" disabled={busy} onClick={() => save({ notice: "" }, "Warning banner removed.")}>Remove warning</button>}
      </div>
      {data.notice && <p className="adm-hint">Showing now: “{data.notice}”. It is hidden automatically while maintenance is on.</p>}
    </div>
  </>;
}

/* ---------- Players ---------- */
const REPORT_REASONS = { name: "Rude name or motto", abuse: "Abuse or harassment", cheating: "Cheating", other: "Something else" };

// What players have reported about each other. Open a player to ban them, clear their motto or change their password.
function Reports({ notify, onPlayer }) {
  const [closed, setClosed] = useState(false);
  const [rows, setRows] = useState(null);
  const [error, setError] = useState("");
  async function load(showClosed = closed) {
    try { setRows(await call(`/admin/reports${showClosed ? "?closed=true" : ""}`)); setError(""); } catch (e) { setError(e.message); }
  }
  useEffect(() => { setRows(null); load(closed); }, [closed]);
  async function resolve(row, all) {
    try { const r = await call(`/admin/reports/${row.id}/resolve${all ? "?all=true" : ""}`, { method: "POST" }); notify(r.closed === 1 ? "Report closed." : `${r.closed} reports closed.`); load(); }
    catch (e) { notify(e.message, true); }
  }
  return <>
    <div className="adm-head"><h2>Reports</h2>
      <div className="adm-inline"><button className={!closed ? "" : "ghost"} onClick={() => setClosed(false)}>Open</button><button className={closed ? "" : "ghost"} onClick={() => setClosed(true)}>Closed</button></div>
      <p className="adm-muted">What players reported about each other, newest first. Click a name to open that player, where you can ban them, clear their motto or picture. Close a report once it is dealt with.</p>
    </div>
    {error && <p className="adm-error">{error}</p>}
    {!rows ? <p className="adm-muted">Loading…</p> : rows.length === 0 ? <p className="adm-muted">{closed ? "No closed reports yet." : "No open reports. All quiet."}</p> :
      <table className="adm-table"><thead><tr><th>Reported</th><th>Reason</th><th>Note</th><th>From</th><th>When</th>{!closed && <th></th>}</tr></thead>
        <tbody>{rows.map((r) => <tr key={r.id} className={r.reportedBanned ? "banned" : ""}>
          <td><button className="adm-link" onClick={() => onPlayer(r.reportedId)}><b>{r.reported}</b></button>{r.reportedBanned && <span className="adm-tag bad">banned</span>}{r.openAgainst > 1 && !closed && <span className="adm-tag">{r.openAgainst} open</span>}{r.reportedMotto && <small className="adm-block">“{r.reportedMotto}”</small>}</td>
          <td>{REPORT_REASONS[r.reason] || r.reason}</td>
          <td>{r.note || <span className="adm-muted">—</span>}</td>
          <td>{r.reporter}</td>
          <td>{ago(r.createdAtUtc)}{closed && r.resolvedBy && <small className="adm-block">closed by {r.resolvedBy}</small>}</td>
          {!closed && <td><div className="adm-inline"><button onClick={() => resolve(r, false)}>Close</button>{r.openAgainst > 1 && <button className="ghost" onClick={() => resolve(r, true)}>Close all {r.openAgainst}</button>}</div></td>}
        </tr>)}</tbody></table>}
  </>;
}

function Players({ notify, onPlayer }) {
  const [query, setQuery] = useState("");
  const [rows, setRows] = useState(null);
  const [error, setError] = useState("");
  async function search(q = query) {
    try { setRows(await call(`/admin/players?q=${encodeURIComponent(q)}`)); setError(""); } catch (e) { setError(e.message); }
  }
  useEffect(() => { search(""); }, []);
  return <>
    <div className="adm-head"><h2>Players</h2>
      <form className="adm-inline" onSubmit={(e) => { e.preventDefault(); search(); }}><input className="adm-search" placeholder="Name or email" value={query} onChange={(e) => setQuery(e.target.value)} /><button>Search</button></form>
      <p className="adm-muted">Most recently active first. Click a player to see everything about them and make changes.</p>
    </div>
    {error && <p className="adm-error">{error}</p>}
    {!rows ? <p className="adm-muted">Loading…</p> : <table className="adm-table click"><thead><tr><th>Player</th><th>Level</th><th>Class</th><th>League</th><th>Rating</th><th>Season</th><th>Coins</th><th>Gems</th><th>Joined</th><th>Last seen</th></tr></thead>
      <tbody>{rows.map((p) => <tr key={p.id} className={p.banned ? "banned" : ""} onClick={() => onPlayer(p.id)}>
        <td><b>{p.username}</b>{p.isAdmin && <span className="adm-tag">admin</span>}{p.banned && <span className="adm-tag bad">banned</span>}<small className="adm-block">{p.email}</small></td>
        <td>{p.level}</td>
        <td>{p.className || "—"}</td>
        <td>{p.league} · {p.points} pts</td>
        <td>{p.skillRating}</td>
        <td>{p.seasonWins}W / {p.seasonMatches}</td>
        <td>{p.coins.toLocaleString()}</td>
        <td>{p.gems.toLocaleString()}</td>
        <td>{ago(p.createdAtUtc)}</td>
        <td>{ago(p.lastSeenAtUtc)}</td>
      </tr>)}</tbody></table>}
    {rows && rows.length === 50 && <p className="adm-muted">Showing 50. Search to narrow it down.</p>}
  </>;
}

function PlayerDetail({ id, me, notify, onMatch, onClose }) {
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  const [wallet, setWallet] = useState(null);
  const [password, setPassword] = useState("");
  const [letter, setLetter] = useState({ subject: "", body: "" });
  const [catalog, setCatalog] = useState({ items: [], talismans: [] });
  const [giveItem, setGiveItem] = useState("");
  const [giveTalisman, setGiveTalisman] = useState("");
  const [busy, setBusy] = useState(false);

  async function load() {
    try {
      const d = await call(`/admin/players/${id}`);
      setData(d);
      setWallet({ coins: d.player.coins, gems: d.player.gems, banned: d.player.banned, isAdmin: d.player.isAdmin, materials: Object.fromEntries((d.materials || []).map((m) => [m.key, m.count])) });
    } catch (e) { setError(e.message); }
  }
  useEffect(() => {
    load();
    Promise.all([call("/admin/items"), call("/admin/talismans")]).then(([i, t]) => setCatalog({ items: i.items, talismans: t })).catch(() => {});
  }, [id]);

  async function act(fn, done) {
    setBusy(true);
    try { await fn(); notify(done); await load(); } catch (e) { notify(e.message, true); }
    setBusy(false);
  }
  const self = data && data.player.username === me.username;
  const saveWallet = () => {
    if (wallet.banned && !data.player.banned && !window.confirm(`Ban ${data.player.username}? They will be signed out of the game.`)) return;
    act(() => call(`/admin/players/${id}`, { method: "PUT", body: JSON.stringify({ coins: Number(wallet.coins) || 0, gems: Number(wallet.gems) || 0, banned: wallet.banned, isAdmin: wallet.isAdmin, materials: Object.fromEntries(Object.entries(wallet.materials || {}).map(([k, v]) => [k, Math.max(0, Number(v) || 0)])) }) }), "Player saved.");
  };

  return <div className="adm-drawer" role="dialog" aria-modal="true" onClick={(e) => { if (e.target === e.currentTarget) onClose(); }}>
    <div className="adm-drawer-body">
      <button className="ghost adm-close" onClick={onClose}>Close</button>
      {error && <p className="adm-error">{error}</p>}
      {!data ? <p className="adm-muted">Loading…</p> : <>
        <div className="adm-profile">
          <span className="adm-avatar">{data.player.avatarUrl ? <img src={data.player.avatarUrl} alt="" /> : data.player.username[0].toUpperCase()}</span>
          <div>
            <h2>{data.player.username}{data.player.isAdmin && <span className="adm-tag">admin</span>}{data.player.banned && <span className="adm-tag bad">banned</span>}</h2>
            <p className="adm-muted">{data.player.email}</p>
            {data.player.motto && <p className="adm-motto">“{data.player.motto}”</p>}
            <div className="adm-actions left tight">
              {data.player.avatarUrl && <button className="ghost" disabled={busy} onClick={() => window.confirm("Remove this player's picture?") && act(() => call(`/admin/players/${id}/avatar`, { method: "DELETE" }), "Picture removed.")}>Remove picture</button>}
              {data.player.motto && <button className="ghost" disabled={busy} onClick={() => window.confirm("Clear this player's motto?") && act(() => call(`/admin/players/${id}/motto`, { method: "DELETE" }), "Motto cleared.")}>Clear motto</button>}
            </div>
          </div>
        </div>
        <div className="adm-facts">
          <div><span>Level</span><b>{data.player.level} · {data.player.xp.toLocaleString()} XP</b></div>
          <div><span>Class</span><b>{data.player.className || "Not chosen"}</b></div>
          <div><span>League</span><b>{data.player.league} · {data.player.points} pts</b></div>
          <div><span>Rating</span><b>{data.player.skillRating}</b></div>
          <div><span>This season</span><b>{data.player.seasonWins}W of {data.player.seasonMatches}</b></div>
          <div><span>All PvP</span><b>{data.record.pvp.wins}W · {data.record.pvp.losses}L · {data.record.pvp.draws}D</b></div>
          <div><span>PvP win rate</span><b>{pct(data.record.pvp.winRate)}</b></div>
          <div><span>Practice duels</span><b>{data.record.practice}</b></div>
          <div><span>Win streak</span><b>{data.player.winStreak} (best {data.player.bestWinStreak})</b></div>
          <div><span>Unfinished duels</span><b>{data.record.unfinished}</b></div>
          <div><span>Tutorial</span><b>{data.player.tutorialDone ? "Done" : "Not done"}</b></div>
          <div><span>Story chapter</span><b>{data.player.storyChapter}</b></div>
          <div><span>Joined</span><b>{date(data.player.createdAtUtc)}</b></div>
          <div><span>Last seen</span><b>{ago(data.player.lastSeenAtUtc)}</b></div>
          <div><span>Unread letters</span><b>{data.unreadLetters}</b></div>
        </div>

        <section className="adm-sec">
          <h3>Wallet, materials and access</h3>
          <div className="adm-grid">
            <Field label="Coins"><input type="number" min="0" value={wallet.coins} onChange={(e) => setWallet({ ...wallet, coins: e.target.value })} /></Field>
            <Field label="Gems"><input type="number" min="0" value={wallet.gems} onChange={(e) => setWallet({ ...wallet, gems: e.target.value })} /></Field>
            <Field label="Banned"><Toggle value={wallet.banned} disabled={self} onChange={(v) => setWallet({ ...wallet, banned: v })} /></Field>
            <Field label="Admin"><Toggle value={wallet.isAdmin} disabled={self} onChange={(v) => setWallet({ ...wallet, isAdmin: v })} /></Field>
          </div>
          <h4 className="adm-subhead">Crafting materials</h4>
          <div className="adm-grid">
            {(data.materials || []).map((m) => <Field key={m.key} label={`${m.icon} ${m.name}`}><input type="number" min="0" value={wallet.materials?.[m.key] ?? 0} onChange={(e) => setWallet({ ...wallet, materials: { ...wallet.materials, [m.key]: e.target.value } })} /></Field>)}
          </div>
          <div className="adm-actions"><button disabled={busy} onClick={saveWallet}>Save</button></div>
        </section>

        <section className="adm-sec">
          <h3>Set a new password</h3>
          <p className="adm-hint">For players who forgot theirs. Tell them the new one privately; they can keep using it.</p>
          <form className="adm-inline" onSubmit={(e) => { e.preventDefault(); act(() => call(`/admin/players/${id}/password`, { method: "POST", body: JSON.stringify({ password }) }), "Password changed.").then(() => setPassword("")); }}>
            <input type="text" autoComplete="off" placeholder="At least 8 characters" value={password} onChange={(e) => setPassword(e.target.value)} />
            <button disabled={busy || password.length < 8}>Set password</button>
          </form>
        </section>

        <section className="adm-sec">
          <h3>Items ({data.items.length})</h3>
          <ul className="adm-chips">{data.items.map((i) => <li key={i.key}>{i.name}{i.equipped && <em>worn</em>}
            <button className="ghost" disabled={busy} title="Take away" onClick={() => window.confirm(`Take ${i.name} from ${data.player.username}?`) && act(() => call(`/admin/players/${id}/items/${i.key}`, { method: "DELETE" }), `${i.name} removed.`)}>×</button></li>)}</ul>
          <div className="adm-inline">
            <select value={giveItem} onChange={(e) => setGiveItem(e.target.value)}><option value="">Give an item…</option>
              {catalog.items.filter((i) => !data.items.some((o) => o.key === i.key)).map((i) => <option key={i.key} value={i.key}>{i.name} ({i.kind})</option>)}</select>
            <button disabled={busy || !giveItem} onClick={() => act(() => call(`/admin/players/${id}/items`, { method: "POST", body: JSON.stringify({ key: giveItem }) }), "Item given.").then(() => setGiveItem(""))}>Give</button>
          </div>
        </section>

        <section className="adm-sec">
          <h3>Talismans ({data.talismans.length})</h3>
          <ul className="adm-chips">{data.talismans.map((t) => <li key={t.key}>{t.name}{t.equipped && <em>equipped</em>}
            <button className="ghost" disabled={busy} title="Take away" onClick={() => window.confirm(`Take ${t.name} from ${data.player.username}?`) && act(() => call(`/admin/players/${id}/talismans/${t.key}`, { method: "DELETE" }), `${t.name} removed.`)}>×</button></li>)}</ul>
          <div className="adm-inline">
            <select value={giveTalisman} onChange={(e) => setGiveTalisman(e.target.value)}><option value="">Give a talisman…</option>
              {catalog.talismans.filter((t) => !data.talismans.some((o) => o.key === t.key)).map((t) => <option key={t.key} value={t.key}>{t.name}</option>)}</select>
            <button disabled={busy || !giveTalisman} onClick={() => act(() => call(`/admin/players/${id}/talismans`, { method: "POST", body: JSON.stringify({ key: giveTalisman }) }), "Talisman given.").then(() => setGiveTalisman(""))}>Give</button>
          </div>
        </section>

        <section className="adm-sec">
          <h3>Send a letter</h3>
          <div className="adm-grid">
            <Field label="Subject" wide><input value={letter.subject} maxLength={120} onChange={(e) => setLetter({ ...letter, subject: e.target.value })} /></Field>
            <Field label="Message" wide><textarea rows={3} value={letter.body} onChange={(e) => setLetter({ ...letter, body: e.target.value })} /></Field>
          </div>
          <div className="adm-actions"><button disabled={busy || !letter.subject.trim() || !letter.body.trim()} onClick={() => act(() => call(`/admin/players/${id}/letter`, { method: "POST", body: JSON.stringify(letter) }), "Letter sent.").then(() => setLetter({ subject: "", body: "" }))}>Send to {data.player.username}</button></div>
        </section>

        <section className="adm-sec">
          <h3>Recent duels</h3>
          <MatchTable rows={data.matches} onMatch={onMatch} />
        </section>
      </>}
    </div>
  </div>;
}

/* ---------- Matches ---------- */
function Matches({ onMatch }) {
  const [status, setStatus] = useState("all");
  const [mode, setMode] = useState("all");
  const [q, setQ] = useState("");
  const [applied, setApplied] = useState("");
  const [rows, , error, load] = useLoad(`/admin/matches?status=${status}&mode=${mode}&q=${encodeURIComponent(applied)}`);
  return <>
    <div className="adm-head"><h2>Matches</h2>
      <form className="adm-inline" onSubmit={(e) => { e.preventDefault(); setApplied(q); }}>
        <select value={status} onChange={(e) => setStatus(e.target.value)}><option value="all">All</option><option value="active">In progress</option><option value="finished">Finished</option></select>
        <select value={mode} onChange={(e) => setMode(e.target.value)}><option value="all">Every mode</option><option value="ranked">Ranked</option><option value="casual">Casual</option><option value="practice">Practice</option></select>
        <input className="adm-search" placeholder="Player name" value={q} onChange={(e) => setQ(e.target.value)} />
        <button>Search</button><button type="button" className="ghost" onClick={load}>Refresh</button>
      </form>
      <p className="adm-muted">The 60 newest that match. Click a duel to see every round, or to close one that is stuck.</p>
    </div>
    {error && <p className="adm-error">{error}</p>}
    {!rows ? <p className="adm-muted">Loading…</p> : <MatchTable rows={rows} onMatch={onMatch} />}
  </>;
}

function MatchTable({ rows, onMatch }) {
  if (!rows?.length) return <p className="adm-muted">No duels yet.</p>;
  return <table className="adm-table click"><thead><tr><th>Started</th><th>Mode</th><th>Player A</th><th>Player B</th><th>Result</th><th>Turns</th></tr></thead>
    <tbody>{rows.map((m) => <tr key={m.id} onClick={() => onMatch(m.id)}>
      <td>{ago(m.createdAtUtc)}</td>
      <td><span className={`adm-tag ${m.mode.startsWith("practice") ? "dim" : m.mode === "ranked" ? "" : "alt"}`}>{m.mode}</span></td>
      <td><b>{m.playerA.name}</b><small className="adm-block">{m.playerA.className}{m.playerA.talisman ? ` · ${m.playerA.talisman}` : ""}</small></td>
      <td><b>{m.playerB.name}</b><small className="adm-block">{m.playerB.className}{m.playerB.talisman ? ` · ${m.playerB.talisman}` : ""}</small></td>
      <td>{m.status === "in progress" ? <span className="adm-tag alt">in progress</span> : m.status === "draw" ? "Draw" : <>Winner: <b>{m.winner}</b></>}</td>
      <td>{m.turns}</td>
    </tr>)}</tbody></table>;
}

function MatchDetail({ id, notify, onPlayer, onClose }) {
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  const load = () => call(`/admin/matches/${id}`).then(setData).catch((e) => setError(e.message));
  useEffect(() => { load(); }, [id]);
  async function close() {
    if (!window.confirm("Close this duel? Nobody wins and no rewards are given.")) return;
    try { await call(`/admin/matches/${id}/close`, { method: "POST" }); notify("Duel closed."); load(); } catch (e) { notify(e.message, true); }
  }
  const m = data?.match;
  const side = (p) => <div className="adm-side">
    <b>{p.name}</b><span>{p.className}</span><span>{p.talisman ? `Talisman: ${p.talisman}` : "No talisman"}</span><span>HP now: {p.hp}</span>
  </div>;
  return <div className="adm-drawer" role="dialog" aria-modal="true" onClick={(e) => { if (e.target === e.currentTarget) onClose(); }}>
    <div className="adm-drawer-body">
      <button className="ghost adm-close" onClick={onClose}>Close</button>
      {error && <p className="adm-error">{error}</p>}
      {!data ? <p className="adm-muted">Loading…</p> : <>
        <h2>{m.playerA.name} vs {m.playerB.name}</h2>
        <p className="adm-muted">{m.mode} · started {date(m.createdAtUtc)}{m.completedAtUtc ? ` · ended ${date(m.completedAtUtc)}` : " · still in progress"}</p>
        <div className="adm-versus">{side(m.playerA)}<span className="adm-vs">VS</span>{side(m.playerB)}</div>
        <div className="adm-facts">
          <div><span>Result</span><b>{m.status === "in progress" ? "In progress" : m.status === "draw" ? "Draw" : `${m.winner} won`}</b></div>
          <div><span>Turns</span><b>{m.turns}</b></div>
          <div><span>Points A / B</span><b>{data.rewards.pointsDeltaA} / {data.rewards.pointsDeltaB}</b></div>
          <div><span>Rating A / B</span><b>{data.rewards.ratingDeltaA} / {data.rewards.ratingDeltaB}</b></div>
          <div><span>Coins A / B</span><b>{data.rewards.coinsA} / {data.rewards.coinsB}</b></div>
          <div><span>Talisman uses A / B</span><b>{data.talismanUses.a} / {data.talismanUses.b}</b></div>
        </div>
        <p className="adm-log">{data.now.lastLog}</p>
        {m.status === "in progress" && <div className="adm-actions left"><button className="danger" onClick={close}>Close this duel (no result)</button></div>}
        <h3 className="adm-sub">Rounds</h3>
        {data.rounds.length === 0 ? <p className="adm-muted">No rounds played yet.</p> :
          <table className="adm-table"><thead><tr><th>#</th><th>{m.playerA.name}</th><th>{m.playerB.name}</th><th>HP after</th><th>What happened</th></tr></thead>
            <tbody>{data.rounds.map((r) => <tr key={r.turn}><td>{r.turn}</td><td>{r.stateA}<small className="adm-block">{r.runeA} · {r.formA}</small></td>
              <td>{r.stateB}<small className="adm-block">{r.runeB} · {r.formB}</small></td><td>{r.hpA} / {r.hpB}</td><td className="adm-muted">{r.log}</td></tr>)}</tbody></table>}
        <div className="adm-actions left">
          {m.playerA.name !== "The Shade" && <button className="ghost" onClick={() => { onClose(); onPlayer(m.playerA.id); }}>Open {m.playerA.name}</button>}
          {m.playerB.name !== "The Shade" && <button className="ghost" onClick={() => { onClose(); onPlayer(m.playerB.id); }}>Open {m.playerB.name}</button>}
        </div>
      </>}
    </div>
  </div>;
}

/* ---------- Items ---------- */
function Items({ notify }) {
  const [data, setData, error, load] = useLoad("/admin/items");
  const [selected, setSelected] = useState(null);
  const [form, setForm] = useState(null);
  const [filter, setFilter] = useState("all");
  const [search, setSearch] = useState("");
  const [busy, setBusy] = useState(false);

  const items = useMemo(() => (data?.items || []).filter((i) =>
    (filter === "all" || i.kind === filter) && (!search || i.name.toLowerCase().includes(search.toLowerCase()) || i.key.includes(search.toLowerCase()))), [data, filter, search]);

  function pick(item) {
    setSelected(item.key);
    setForm({ ...item, ...item.stats, isNew: false });
  }
  function startNew() {
    setSelected(null);
    setForm({ isNew: true, key: "", name: "", kind: data.slots[0]?.key || "helmet", icon: "✦", description: "", rarity: "common", priceCoins: 300, priceGems: 0, inShop: true, image: "", imageUrl: "", owned: 0, equipped: 0, ...Object.fromEntries(STATS.map((s) => [s, 0])) });
  }
  const set = (key, value) => setForm((f) => ({ ...f, [key]: value }));
  // Saved rows come back without the ownership counts, so keep the ones already shown.
  const merge = (saved) => setData((d) => ({ ...d, items: d.items.map((i) => (i.key === saved.key ? { ...i, ...saved } : i)) }));

  async function save() {
    setBusy(true);
    try {
      const body = {
        key: form.key, name: form.name, kind: form.kind, icon: form.icon, description: form.description, rarity: form.rarity, image: form.image,
        priceCoins: Number(form.priceCoins) || 0, priceGems: Number(form.priceGems) || 0, inShop: Boolean(form.inShop),
        ...Object.fromEntries(STATS.map((s) => [s, Number(form[s]) || 0]))
      };
      const saved = form.isNew
        ? await call("/admin/items", { method: "POST", body: JSON.stringify(body) })
        : await call(`/admin/items/${form.key}`, { method: "PUT", body: JSON.stringify(body) });
      await load();
      setSelected(saved.key);
      setForm((f) => ({ ...f, ...saved, ...saved.stats, isNew: false }));
      notify(form.isNew ? `${saved.name} created.` : `${saved.name} saved.`);
    } catch (e) { notify(e.message, true); }
    setBusy(false);
  }

  // A chosen file opens the crop window first; the cropped picture is what gets uploaded.
  const [cropFile, setCropFile] = useState(null);
  async function upload(file) {
    if (!file || form.isNew) return;
    setBusy(true);
    try {
      const body = new FormData();
      body.append("file", file);
      const saved = await call(`/admin/items/${form.key}/image`, { method: "POST", body });
      merge(saved);
      setForm((f) => ({ ...f, image: saved.image, imageUrl: saved.imageUrl }));
      notify("Picture uploaded. Players see it on their next refresh.");
    } catch (e) { notify(e.message, true); }
    setBusy(false);
  }

  async function resetImage() {
    setBusy(true);
    try {
      const saved = await call(`/admin/items/${form.key}/image`, { method: "DELETE" });
      merge(saved);
      setForm((f) => ({ ...f, image: saved.image, imageUrl: saved.imageUrl }));
      notify("Picture reset to the default file.");
    } catch (e) { notify(e.message, true); }
    setBusy(false);
  }

  if (error) return <p className="adm-error">{error}</p>;
  if (!data) return <p className="adm-muted">Loading…</p>;
  const totalPoints = form ? STATS.reduce((sum, s) => sum + (Number(form[s]) || 0), 0) : 0;
  return <>
    <div className="adm-head"><h2>Items</h2><button onClick={startNew}>New item</button></div>
    <div className="adm-split">
      <div className="adm-list">
        <div className="adm-filters">
          <input placeholder="Search items" value={search} onChange={(e) => setSearch(e.target.value)} />
          <select value={filter} onChange={(e) => setFilter(e.target.value)}><option value="all">All slots</option>{data.slots.map((s) => <option key={s.key} value={s.key}>{s.name}</option>)}</select>
        </div>
        {items.map((item) => <button key={item.key} className={`adm-row ${selected === item.key ? "on" : ""}`} onClick={() => pick(item)}>
          <Thumb item={item} />
          <span><b>{item.name}</b><small>{item.kind} · {item.rarity}{item.inShop ? "" : " · not in shop"} · owned by {item.owned ?? 0}</small></span>
          <em>{item.priceGems ? `${item.priceGems} gems` : `${item.priceCoins} c`}</em>
        </button>)}
      </div>
      <div className="adm-editor">
        {!form && <p className="adm-muted">Pick an item to edit it, or make a new one.</p>}
        {form && <>
          {!form.isNew && <div className="adm-facts small">
            <div><span>Owned by</span><b>{form.owned ?? 0} players</b></div>
            <div><span>Worn by</span><b>{form.equipped ?? 0} players</b></div>
            <div><span>Starter item</span><b>{form.isStarter ? "Yes, everyone gets it" : "No"}</b></div>
            <div><span>Total points</span><b>{totalPoints}</b></div>
          </div>}
          <div className="adm-image">
            <Thumb item={form} big />
            <div>
              <p className="adm-muted">{form.image ? "Uploaded picture" : "Default file: /items/" + (form.key || "<key>") + ".png"}</p>
              {form.isNew ? <p className="adm-muted">Save the item first, then upload its picture.</p> : <>
                <label className="adm-file"><input type="file" accept="image/png,image/jpeg,image/webp" disabled={busy} onChange={(e) => { setCropFile(e.target.files?.[0] || null); e.target.value = ""; }} />Upload picture</label>
                {cropFile && <ImageCropper file={cropFile} shape="square" onCancel={() => setCropFile(null)} onDone={(f) => { setCropFile(null); upload(f); }} />}
                {form.image && <button className="ghost" disabled={busy} onClick={resetImage}>Use default file</button>}
              </>}
              <p className="adm-hint">PNG, JPEG or WebP, up to 1 MB. Square works best; WebP keeps files small.</p>
            </div>
          </div>
          <div className="adm-grid">
            {form.isNew && <Field label="Key (permanent, e.g. storm-helm)"><input value={form.key} onChange={(e) => set("key", e.target.value.toLowerCase().replace(/[^a-z0-9-]/g, ""))} /></Field>}
            <Field label="Name"><input value={form.name} onChange={(e) => set("name", e.target.value)} /></Field>
            <Field label="Slot"><select value={form.kind} onChange={(e) => set("kind", e.target.value)}>{data.slots.map((s) => <option key={s.key} value={s.key}>{s.name}</option>)}</select></Field>
            <Field label="Rarity"><select value={form.rarity} onChange={(e) => set("rarity", e.target.value)}>{RARITIES.map((r) => <option key={r}>{r}</option>)}</select></Field>
            <Field label="Symbol (shown if no picture)"><input value={form.icon} onChange={(e) => set("icon", e.target.value)} maxLength={4} /></Field>
            <Field label="Price in coins"><input type="number" min="0" value={form.priceCoins} onChange={(e) => set("priceCoins", e.target.value)} /></Field>
            <Field label="Price in gems (0 = coins)"><input type="number" min="0" value={form.priceGems} onChange={(e) => set("priceGems", e.target.value)} /></Field>
            <Field label="Sold in the shop"><Toggle value={form.inShop} onChange={(v) => set("inShop", v)} /></Field>
            <Field label="Description" wide><textarea rows={2} value={form.description} onChange={(e) => set("description", e.target.value)} /></Field>
          </div>
          <h3 className="adm-sub">Attribute points (0–5 each; each attribute is capped in duels)</h3>
          <div className="adm-stat-grid">{STATS.map((s) => <Field key={s} label={s}><input type="number" min="0" max="5" value={form[s]} onChange={(e) => set(s, e.target.value)} /></Field>)}</div>
          <div className="adm-actions"><button disabled={busy} onClick={save}>{form.isNew ? "Create item" : "Save changes"}</button></div>
        </>}
      </div>
    </div>
  </>;
}

function Thumb({ item, big }) {
  const [failed, setFailed] = useState(false);
  const src = item.imageUrl || (item.key ? `/items/${item.key}.png` : "");
  useEffect(() => setFailed(false), [src]);
  return <span className={`adm-thumb ${big ? "big" : ""} r-${item.rarity}`}>{src && !failed ? <img src={src} alt="" onError={() => setFailed(true)} /> : <i>{item.icon || "✦"}</i>}</span>;
}

/* ---------- Talismans ---------- */
// The numbers that decide how a talisman plays, read from what the server says it does now.
const talismanNumbers = (t) => ({ charges: t.rules.charges, manaCost: t.rules.manaCost, hpCost: t.rules.hpCost, startHp: t.rules.startHp, startManaChange: t.rules.startManaChange });

function Talismans({ notify }) {
  const [rows, setRows, error] = useLoad("/admin/talismans");
  const [rules] = useLoad("/admin/talismans/rules");
  const [add, setAdd] = useState({ name: "", rule: "" });
  const [busy, setBusy] = useState(false);
  const ruleName = (key) => ({ "lucky-knot": "Free rerolls (Lucky Knot)", "mirror-shard": "Flip the D8 (Mirror Shard)", "ember-coal": "Mana on a lost clash (Ember Coal)", "iron-seal": "Block the winner's +2 (Iron Seal)", "gamblers-coin": "Reroll both dice (Gambler's Coin)", "patient-stone": "Mana now, no shaping (Patient Stone)", "second-wind": "Low-HP comeback (Second Wind)", "twin-mark": "Any state earns +2 (Twin Mark)" }[key] || key);
  const edit = (key, field, value) => setRows((r) => r.map((t) => (t.key === key ? { ...t, [field]: value, dirty: true } : t)));
  const editNum = (t, field, value) => edit(t.key, "numbers", { ...(t.numbers || talismanNumbers(t)), [field]: value });
  async function save(t) {
    const n = t.numbers || talismanNumbers(t);
    try {
      const saved = await call(`/admin/talismans/${t.key}`, { method: "PUT", body: JSON.stringify({
        name: t.name, icon: t.icon, effect: t.effect, drawback: t.drawback, priceCoins: Number(t.priceCoins) || 0,
        enabled: t.enabled, ranked: t.ranked, rarity: t.rarity, budget: Number(t.budget) || 0,
        rule: t.builtIn ? undefined : t.rule,
        charges: Number(n.charges) || 0, manaCost: Number(n.manaCost) || 0, hpCost: Number(n.hpCost) || 0,
        startHp: Number(n.startHp) || 30, startManaChange: Number(n.startManaChange) || 0
      }) });
      setRows((r) => r.map((x) => (x.key === t.key ? saved : x)));
      notify(saved.warnings.length ? `${saved.name} saved, but its text still leaves something out.` : `${saved.name} saved. New duels use it straight away.`, saved.warnings.length > 0);
    } catch (e) { notify(e.message, true); }
  }
  async function create() {
    setBusy(true);
    try {
      const made = await call("/admin/talismans", { method: "POST", body: JSON.stringify({ name: add.name, rule: add.rule, rarity: "common", budget: 3, priceCoins: 500 }) });
      setRows((r) => [...r, made]);
      setAdd({ name: "", rule: "" });
      notify(`${made.name} made. It is turned off until you write its text and turn it on.`);
    } catch (e) { notify(e.message, true); }
    setBusy(false);
  }
  async function remove(t) {
    if (!window.confirm(`Delete ${t.name}? This cannot be undone.`)) return;
    try { await call(`/admin/talismans/${t.key}`, { method: "DELETE" }); setRows((r) => r.filter((x) => x.key !== t.key)); notify(`${t.name} deleted.`); }
    catch (e) { notify(e.message, true); }
  }
  if (error) return <p className="adm-error">{error}</p>;
  if (!rows) return <p className="adm-muted">Loading…</p>;
  return <>
    <div className="adm-head"><h2>Talismans</h2>
      <p className="adm-muted">Each card shows what the talisman really does in duels, then the text players read in the shop and in duels. If the text leaves a rule out, a warning tells you what to add. The symbol is drawn on the talisman's paper slip; a picture uploaded on the Pictures tab replaces the slip.</p>
    </div>
    <div className="adm-card adm-new-talisman">
      <div className="adm-card-head"><span className="adm-tal-icon">+</span><div><b>Make a new talisman</b><small>It follows one of the game's talisman rules, with its own name, symbol, picture, text, price and numbers. New rules need code.</small></div></div>
      <div className="adm-grid">
        <Field label="Name"><input value={add.name} maxLength={40} onChange={(e) => setAdd({ ...add, name: e.target.value })} placeholder="Frost Charm" /></Field>
        <Field label="Works like"><select value={add.rule} onChange={(e) => setAdd({ ...add, rule: e.target.value })}><option value="">Choose a rule…</option>
          {(rules || []).map((r) => <option key={r.key} value={r.key}>{ruleName(r.key)}</option>)}</select></Field>
      </div>
      {add.rule && <p className="adm-muted">{(rules || []).find((r) => r.key === add.rule)?.behaviour.behaviour}</p>}
      <div className="adm-actions"><button disabled={busy || !add.name.trim() || !add.rule} onClick={create}>Make talisman</button></div>
    </div>
    <div className="adm-cards">{rows.map((t) => { const n = t.numbers || talismanNumbers(t); const rule = t.rule; return <div key={t.key} className={`adm-card ${t.enabled ? "" : "off"}`}>
      <div className="adm-card-head">
        <span className="adm-tal-icon">{t.icon}</span>
        <div><b>{t.name}</b><small>{t.key} · {t.rarity} · {t.budget} power points{t.builtIn ? "" : ` · works like ${ruleName(rule)}`}{t.enabled ? "" : " · turned off"}{t.ranked ? "" : " · not in ranked"}</small></div>
      </div>

      <div className="adm-rules">
        <span className="adm-label">What it does in duels</span>
        <p>{t.rules.behaviour}</p>
        <ul>{t.rules.facts.map((f) => <li key={f}>{f}</li>)}</ul>
      </div>
      {t.warnings.length > 0 && <div className="adm-warn"><b>Text does not match the rules</b><ul>{t.warnings.map((w) => <li key={w}>{w}</li>)}</ul></div>}

      <div className="adm-facts small">
        <div><span>Owned by</span><b>{t.stats?.owned ?? 0}</b></div>
        <div><span>Equipped by</span><b>{t.stats?.equipped ?? 0}</b></div>
        <div><span>PvP duels</span><b>{t.stats?.pvp.duels ?? 0}</b></div>
        <div><span>PvP win rate</span><b>{pct(t.stats?.pvp.winRate)}</b></div>
      </div>

      <div className="adm-preview"><span className="adm-label">Players read</span><p><b>{t.name}</b> — {t.effect}{t.drawback ? <> <em>{t.drawback}</em></> : null}</p></div>

      <div className="adm-grid">
        <Field label="Name"><input value={t.name} onChange={(e) => edit(t.key, "name", e.target.value)} /></Field>
        <Field label="Symbol on the slip (a rune works best)"><input value={t.icon} maxLength={4} onChange={(e) => edit(t.key, "icon", e.target.value)} /></Field>
        <Field label="Price in coins"><input type="number" min="0" value={t.priceCoins} onChange={(e) => edit(t.key, "priceCoins", e.target.value)} /></Field>
        <Field label="Rarity"><select value={t.rarity} onChange={(e) => edit(t.key, "rarity", e.target.value)}>{RARITIES.map((r) => <option key={r}>{r}</option>)}</select></Field>
        <Field label="Power points (budget)"><input type="number" min="0" max="10" value={t.budget} onChange={(e) => edit(t.key, "budget", e.target.value)} /></Field>
        <Field label="Effect text (what players read)" wide><textarea rows={2} value={t.effect} onChange={(e) => edit(t.key, "effect", e.target.value)} /></Field>
        <Field label="Cost text (the downside players read)" wide><input value={t.drawback} onChange={(e) => edit(t.key, "drawback", e.target.value)} /></Field>
        <Field label="Turned on (shop and duels)"><Toggle value={t.enabled} onChange={(v) => edit(t.key, "enabled", v)} /></Field>
        <Field label="Allowed in ranked"><Toggle value={t.ranked} onChange={(v) => edit(t.key, "ranked", v)} /></Field>
      </div>
      <h3 className="adm-sub">How it plays</h3>
      <div className="adm-grid">
        {!t.builtIn && <Field label="Works like"><select value={rule} onChange={(e) => edit(t.key, "rule", e.target.value)}>{(rules || []).map((r) => <option key={r.key} value={r.key}>{ruleName(r.key)}</option>)}</select></Field>}
        {rule !== "second-wind" && <Field label={rule === "ember-coal" ? "Uses per duel (0 = every time)" : "Uses per duel"}><input type="number" min={rule === "ember-coal" ? 0 : 1} max="3" value={n.charges} onChange={(e) => editNum(t, "charges", e.target.value)} /></Field>}
        {t.rules.active && <Field label="Mana per use"><input type="number" min="0" max="3" value={n.manaCost} onChange={(e) => editNum(t, "manaCost", e.target.value)} /></Field>}
        {t.rules.active && <Field label="HP per use"><input type="number" min="0" max="3" value={n.hpCost} onChange={(e) => editNum(t, "hpCost", e.target.value)} /></Field>}
        <Field label="Starting HP (20–30)"><input type="number" min="20" max="30" value={n.startHp} onChange={(e) => editNum(t, "startHp", e.target.value)} /></Field>
        <Field label="Starting mana change (−2 to +2)"><input type="number" min="-2" max="2" value={n.startManaChange} onChange={(e) => editNum(t, "startManaChange", e.target.value)} /></Field>
      </div>
      <div className="adm-actions"><button disabled={!t.dirty} onClick={() => save(t)}>Save</button>{!t.builtIn && <button className="ghost" onClick={() => remove(t)}>Delete</button>}</div>
    </div>; })}</div>
  </>;
}

/* ---------- Forge ---------- */
function ForgeAdmin({ notify }) {
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  const [rows, setRows] = useState([]);
  const [add, setAdd] = useState({ resultType: "item", resultKey: "", ingredients: "iron-ore:5", coins: 0, minLevel: 1 });
  async function load() {
    try { const d = await call("/admin/forge"); setData(d); setRows(d.recipes); setError(""); } catch (e) { setError(e.message); }
  }
  useEffect(() => { load(); }, []);
  const edit = (key, field, value) => setRows((r) => r.map((x) => (x.key === key ? { ...x, [field]: value, dirty: true } : x)));
  const [mats, setMats] = useState({});
  const editMat = (key, field, value) => setMats((m) => ({ ...m, [key]: { ...(m[key] || {}), [field]: value } }));
  async function saveMat(m) {
    const change = mats[m.key];
    try {
      const saved = await call(`/admin/materials/${m.key}`, { method: "PUT", body: JSON.stringify(change) });
      setData((d) => ({ ...d, materials: d.materials.map((x) => (x.key === m.key ? { ...x, ...saved } : x)) }));
      setMats((all) => { const next = { ...all }; delete next[m.key]; return next; });
      notify(`${saved.name} saved. Players see it straight away.`);
    } catch (e) { notify(e.message, true); }
  }
  async function save(r) {
    try {
      const d = await call(`/admin/forge/recipes/${r.key}`, { method: "PUT", body: JSON.stringify({ ingredients: r.ingredients, coins: Number(r.coins) || 0, minLevel: Number(r.minLevel) || 1, enabled: r.enabled }) });
      setData(d); setRows(d.recipes); notify(`${r.name} saved. Players see it straight away.`);
    } catch (e) { notify(e.message, true); }
  }
  async function remove(r) {
    if (!window.confirm(`Remove the recipe for ${r.name}? Players who already forged it keep it.`)) return;
    try { const d = await call(`/admin/forge/recipes/${r.key}`, { method: "DELETE" }); setData(d); setRows(d.recipes); notify("Recipe removed."); } catch (e) { notify(e.message, true); }
  }
  async function create() {
    try {
      const d = await call("/admin/forge/recipes", { method: "POST", body: JSON.stringify({ ...add, coins: Number(add.coins) || 0, minLevel: Number(add.minLevel) || 1 }) });
      setData(d); setRows(d.recipes); setAdd({ ...add, resultKey: "" }); notify("Recipe added.");
    } catch (e) { notify(e.message, true); }
  }
  if (error) return <p className="adm-error">{error}</p>;
  if (!data) return <p className="adm-muted">Loading…</p>;
  const choices = add.resultType === "item" ? data.items : data.talismans;
  const taken = new Set(rows.filter((r) => r.resultType === add.resultType).map((r) => r.resultKey));
  return <>
    <div className="adm-head"><h2>Forge</h2>
      <p className="adm-muted">Recipes turn gathered materials into gear and talismans. Write ingredients as <code>material:count</code> separated by commas, for example <code>iron-ore:5, ember-scale:1</code>. The material keys are listed below. To make an item forge-only, turn off "Sold in the shop" on the Items tab.</p>
    </div>
    <div className="adm-stats small">
      <div><b>{rows.length}</b><span>Recipes</span></div>
      <div><b>{rows.filter((r) => r.enabled).length}</b><span>Turned on</span></div>
      <div><b>{data.materials.length}</b><span>Materials</span></div>
      <div><b>{data.materialsHeld.reduce((sum, m) => sum + m.count, 0).toLocaleString()}</b><span>Materials held by players</span></div>
    </div>
    <p className="adm-muted">Change a material's symbol, name, rarity or hint here. To give it a picture instead of a symbol, use the Pictures tab.</p>
    <table className="adm-table"><thead><tr><th>Symbol</th><th>Material</th><th>Key</th><th>Rarity</th><th>Found in</th><th>Held by players</th><th></th></tr></thead>
      <tbody>{data.materials.map((m) => { const c = { ...m, ...(mats[m.key] || {}) }; return <tr key={m.key}>
        <td className="narrow"><input className="adm-icon-input" value={c.icon} maxLength={4} onChange={(e) => editMat(m.key, "icon", e.target.value)} aria-label={`${m.name} symbol`} /></td>
        <td><input value={c.name} onChange={(e) => editMat(m.key, "name", e.target.value)} aria-label={`${m.name} name`} /><input className="adm-block" value={c.hint} onChange={(e) => editMat(m.key, "hint", e.target.value)} aria-label={`${m.name} hint`} placeholder="Where it is found" /></td>
        <td><code>{m.key}</code></td>
        <td><select value={c.rarity} onChange={(e) => editMat(m.key, "rarity", e.target.value)}>{["common", "rare", "epic", "legendary"].map((r) => <option key={r}>{r}</option>)}</select></td>
        <td>{m.sources.split(",").join(", ")}</td><td>{(data.materialsHeld.find((h) => h.key === m.key)?.count || 0).toLocaleString()}</td>
        <td className="adm-row-actions"><button disabled={!mats[m.key]} onClick={() => saveMat(m)}>Save</button></td>
      </tr>; })}</tbody></table>
    <table className="adm-table"><thead><tr><th>Makes</th><th>Ingredients</th><th>Coins</th><th>Level</th><th>On</th><th>Owned by</th><th></th></tr></thead>
      <tbody>{rows.map((r) => <tr key={r.key} className={r.enabled ? "" : "banned"}>
        <td><b>{r.name || r.resultKey}</b><small className="adm-block">{r.resultType} · {r.rarity}{r.resultType === "item" ? (r.inShop ? " · also in shop" : " · forge only") : ""}</small></td>
        <td><input value={r.ingredients} onChange={(e) => edit(r.key, "ingredients", e.target.value)} aria-label="Ingredients" /></td>
        <td className="narrow"><input type="number" min="0" value={r.coins} onChange={(e) => edit(r.key, "coins", e.target.value)} /></td>
        <td className="narrow"><input type="number" min="1" max="100" value={r.minLevel} onChange={(e) => edit(r.key, "minLevel", e.target.value)} /></td>
        <td><Toggle value={r.enabled} onChange={(v) => edit(r.key, "enabled", v)} /></td>
        <td>{r.resultType === "item" ? r.ownedBy : "—"}</td>
        <td className="adm-row-actions"><button disabled={!r.dirty} onClick={() => save(r)}>Save</button><button className="ghost" onClick={() => remove(r)}>Remove</button></td>
      </tr>)}</tbody></table>
    <div className="adm-panel">
      <h3>Add a recipe</h3>
      <div className="adm-grid">
        <Field label="Makes a"><select value={add.resultType} onChange={(e) => setAdd({ ...add, resultType: e.target.value, resultKey: "" })}><option value="item">Item</option><option value="talisman">Talisman</option></select></Field>
        <Field label={add.resultType === "item" ? "Item" : "Talisman"}><select value={add.resultKey} onChange={(e) => setAdd({ ...add, resultKey: e.target.value })}><option value="">Choose…</option>{choices.filter((x) => !taken.has(x.key)).map((x) => <option key={x.key} value={x.key}>{x.name} ({x.rarity}{x.kind ? `, ${x.kind}` : ""})</option>)}</select></Field>
        <Field label="Ingredients"><input value={add.ingredients} onChange={(e) => setAdd({ ...add, ingredients: e.target.value })} placeholder="iron-ore:5, bone-shard:3" /></Field>
        <Field label="Coins (optional)"><input type="number" min="0" value={add.coins} onChange={(e) => setAdd({ ...add, coins: e.target.value })} /></Field>
        <Field label="Level needed"><input type="number" min="1" max="100" value={add.minLevel} onChange={(e) => setAdd({ ...add, minLevel: e.target.value })} /></Field>
      </div>
      <p className="adm-hint">For a brand-new forge-only item: create it on the Items tab with "Sold in the shop" off, then add its recipe here.</p>
      <div className="adm-actions"><button disabled={!add.resultKey} onClick={create}>Add recipe</button></div>
    </div>
  </>;
}

/* ---------- Attributes ---------- */
function Attributes({ notify }) {
  const [rows, setRows, error] = useLoad("/admin/attributes");
  const edit = (key, field, value) => setRows((r) => r.map((a) => (a.key === key ? { ...a, [field]: value, dirty: true } : a)));
  async function save(a) {
    try {
      const saved = await call(`/admin/attributes/${a.key}`, { method: "PUT", body: JSON.stringify({ name: a.name, effect: a.effect, cap: Number(a.cap) }) });
      setRows((r) => r.map((x) => (x.key === a.key ? saved : x)));
      notify(`${saved.name} saved. It applies to duels that start from now.`);
    } catch (e) { notify(e.message, true); }
  }
  if (error) return <p className="adm-error">{error}</p>;
  if (!rows) return <p className="adm-muted">Loading…</p>;
  return <>
    <div className="adm-head"><h2>Attributes</h2><p className="adm-muted">The cap is the most of each attribute that counts in a duel, however much gear a player wears.</p></div>
    <table className="adm-table"><thead><tr><th></th><th>Name</th><th>Cap</th><th>Effect text</th><th></th></tr></thead>
      <tbody>{rows.map((a) => <tr key={a.key}>
        <td className="adm-icon">{a.icon}</td>
        <td><input value={a.name} onChange={(e) => edit(a.key, "name", e.target.value)} /></td>
        <td className="narrow"><input type="number" min="0" max="10" value={a.cap} onChange={(e) => edit(a.key, "cap", e.target.value)} /></td>
        <td><input value={a.effect} onChange={(e) => edit(a.key, "effect", e.target.value)} /></td>
        <td><button disabled={!a.dirty} onClick={() => save(a)}>Save</button></td>
      </tr>)}</tbody></table>
  </>;
}

/* ---------- Game settings ---------- */
function Settings({ notify }) {
  const [rows, setRows, error] = useLoad("/admin/settings");
  const [search, setSearch] = useState("");
  const edit = (key, value) => setRows((r) => r.map((s) => (s.key === key ? { ...s, value, dirty: true } : s)));
  async function save(s) {
    try {
      const saved = await call(`/admin/settings/${s.key}`, { method: "PUT", body: JSON.stringify({ value: String(s.value) }) });
      setRows((r) => r.map((x) => (x.key === s.key ? saved : x)));
      notify(`${saved.key} is now ${saved.value}. It is live.`);
    } catch (e) { notify(e.message, true); }
  }
  if (error) return <p className="adm-error">{error}</p>;
  if (!rows) return <p className="adm-muted">Loading…</p>;
  const shown = rows.filter((s) => !search || `${s.key} ${s.description}`.toLowerCase().includes(search.toLowerCase()));
  return <>
    <div className="adm-head"><h2>Game settings</h2><input className="adm-search" placeholder="Search settings" value={search} onChange={(e) => setSearch(e.target.value)} /></div>
    <table className="adm-table"><thead><tr><th>Setting</th><th>What it does</th><th>Value</th><th></th></tr></thead>
      <tbody>{shown.map((s) => <tr key={s.key}>
        <td><code>{s.key}</code></td>
        <td className="adm-muted">{s.description}</td>
        <td className="mid"><input value={s.value} onChange={(e) => edit(s.key, e.target.value)} onKeyDown={(e) => { if (e.key === "Enter" && s.dirty) save(s); }} /></td>
        <td><button disabled={!s.dirty} onClick={() => save(s)}>Save</button></td>
      </tr>)}</tbody></table>
  </>;
}

/* ---------- Announce ---------- */
function Announce({ notify }) {
  const [subject, setSubject] = useState("");
  const [body, setBody] = useState("");
  const [busy, setBusy] = useState(false);
  async function send(e) {
    e.preventDefault();
    if (!window.confirm("Send this letter to every player?")) return;
    setBusy(true);
    try {
      const result = await call("/admin/announce", { method: "POST", body: JSON.stringify({ subject, body }) });
      notify(`Sent to ${result.sent} players.`);
      setSubject(""); setBody("");
    } catch (err) { notify(err.message, true); }
    setBusy(false);
  }
  return <>
    <div className="adm-head"><h2>Announce</h2><p className="adm-muted">Sends a letter from “The Rune Council” to every player's mailbox. To write to one player, open them on the Players tab.</p></div>
    <form className="adm-announce" onSubmit={send}>
      <Field label="Subject" wide><input value={subject} maxLength={120} onChange={(e) => setSubject(e.target.value)} /></Field>
      <Field label="Message" wide><textarea rows={8} value={body} onChange={(e) => setBody(e.target.value)} /></Field>
      <div className="adm-actions"><button disabled={busy || !subject.trim() || !body.trim()}>Send to everyone</button></div>
    </form>
  </>;
}

/* ---------- World: where each building stands on the home map ---------- */
const WORLD_PREVIEW_W = 340;
// The map picture the game ships with (frontend/public/world), used until one is uploaded.
const DEFAULT_WORLD_MAP = "/world/default-map.jpg";

function WorldAdmin({ notify }) {
  const [layout, setLayout, error] = useLoad("/admin/world");
  const [uploaded, setUploaded] = useState("");
  const [aspect, setAspect] = useState(2.6);
  const [cropFile, setCropFile] = useState(null);
  const [mapBusy, setMapBusy] = useState(false);
  const mapArt = uploaded || DEFAULT_WORLD_MAP;
  const [picked, setPicked] = useState("");
  const [dirty, setDirty] = useState(false);
  const [saving, setSaving] = useState(false);
  const dragRef = useRef(null);
  useEffect(() => { fetch("/api/v1/art", { cache: "no-store" }).then((r) => r.json()).then((a) => setUploaded(a?.scene?.world || "")).catch(() => {}); }, []);
  async function uploadMap(file) {
    setMapBusy(true);
    try {
      const body = new FormData();
      body.append("file", file);
      const saved = await call("/admin/art/scene/world", { method: "POST", body });
      setUploaded(saved.image);
      notify("Map picture saved. Players see it on their next refresh. Check the pins still sit on the right places.");
    } catch (e) { notify(e.message, true); }
    setMapBusy(false);
  }
  async function resetMap() {
    if (!window.confirm("Go back to the built-in map picture? Your uploaded picture is removed.")) return;
    setMapBusy(true);
    try { await call("/admin/art/scene/world", { method: "DELETE" }); setUploaded(""); notify("Back to the built-in map picture."); }
    catch (e) { notify(e.message, true); }
    setMapBusy(false);
  }
  // The preview takes the map picture's own shape (the drawn world is 2.6 times taller than wide).
  useEffect(() => {
    if (!mapArt) return;
    const img = new Image();
    img.onload = () => { if (img.naturalWidth) setAspect(img.naturalHeight / img.naturalWidth); };
    img.src = mapArt;
  }, [mapArt]);
  if (error) return <p className="adm-error">{error}</p>;
  if (!layout) return <p className="adm-muted">Loading…</p>;
  const previewH = WORLD_PREVIEW_W * aspect;
  const kx = WORLD_PREVIEW_W / layout.width, ky = previewH / layout.height;
  const update = (key, change) => { setLayout((l) => ({ ...l, buildings: l.buildings.map((b) => (b.key === key ? { ...b, ...change } : b)) })); setDirty(true); };
  const onDown = (e, b) => {
    e.preventDefault();
    setPicked(b.key);
    dragRef.current = { key: b.key, sx: e.clientX, sy: e.clientY, x: b.x, y: b.y };
    try { e.currentTarget.setPointerCapture(e.pointerId); } catch { /* the map still follows the pointer */ }
  };
  const onMove = (e) => {
    const d = dragRef.current;
    if (!d) return;
    const x = Math.round(Math.max(0, Math.min(layout.width, d.x + (e.clientX - d.sx) / kx)));
    const y = Math.round(Math.max(0, Math.min(layout.height, d.y + (e.clientY - d.sy) / ky)));
    update(d.key, { x, y });
  };
  const onUp = () => { dragRef.current = null; };
  async function save() {
    setSaving(true);
    try {
      const saved = await call("/admin/world", { method: "PUT", body: JSON.stringify({ buildings: layout.buildings.map(({ key, name, x, y, size, hidden }) => ({ key, name, x, y, size, hidden })) }) });
      setLayout(saved); setDirty(false); notify("World saved. Players see the new layout within a minute.");
    } catch (e) { notify(e.message, true); }
    setSaving(false);
  }
  const sel = layout.buildings.find((b) => b.key === picked);
  return <>
    <div className="adm-head"><h2>World</h2>
      <p className="adm-muted">Home is your map picture, which players drag around. Pin each place onto it: drag a place to where its round badge and name should sit, and switch off the places your picture doesn't have. Leave out any top or bottom bars from the picture; the game draws those itself.</p>
    </div>
    <div className="adm-card adm-world-picture">
      <div className="adm-card-head"><div><b>Map picture</b><small>{uploaded ? "Your uploaded picture" : "The built-in picture (the town scene)"}</small></div></div>
      <div className="adm-actions">
        <label className={`adm-file ${mapBusy ? "busy" : ""}`}><input type="file" accept="image/png,image/jpeg,image/webp" disabled={mapBusy} onChange={(e) => { const f = e.target.files?.[0]; if (f) setCropFile(f); e.target.value = ""; }} />{mapBusy ? "Saving…" : uploaded ? "Replace map picture" : "Upload map picture"}</label>
        {uploaded && <button className="ghost" disabled={mapBusy} onClick={resetMap}>Back to the built-in picture</button>}
      </div>
    </div>
    {cropFile && <ImageCropper file={cropFile} shape="phone" onCancel={() => setCropFile(null)} onDone={(f) => { setCropFile(null); uploadMap(f); }} />}
    <div className="adm-world">
      <div className={`adm-world-map ${mapArt ? "has-picture" : ""}`} style={{ width: WORLD_PREVIEW_W, height: previewH, backgroundImage: mapArt ? `url("${mapArt}")` : undefined }} onPointerMove={onMove} onPointerUp={onUp} onPointerCancel={onUp}>
        {layout.buildings.map((b) => <button type="button" key={b.key} className={`adm-world-pin ${picked === b.key ? "on" : ""} ${b.hidden ? "off" : ""}`}
          style={{ left: b.x * kx, top: b.y * ky, width: mapArt ? undefined : b.size * kx }} onPointerDown={(e) => onDown(e, b)} onClick={() => setPicked(b.key)} aria-label={`${b.name}: drag to move`}>
          <i /><span>{b.name}</span>
        </button>)}
      </div>
      <div className="adm-world-side">
        {sel ? <div className="adm-card">
          <div className="adm-card-head"><div><b>{sel.name}</b><small>{sel.key} · opens {sel.opens}</small></div></div>
          <div className="adm-grid">
            <Field label="Name"><input value={sel.name} maxLength={30} onChange={(e) => update(sel.key, { name: e.target.value })} /></Field>
            <Field label="Show on map"><Toggle value={!sel.hidden} onChange={(v) => update(sel.key, { hidden: !v })} /></Field>
            {!mapArt && <Field label={`Drawn size (${sel.size})`}><input type="range" min="80" max="600" step="10" value={sel.size} onChange={(e) => update(sel.key, { size: Number(e.target.value) })} /></Field>}
            <Field label="Across (0–1000)"><input type="number" min="0" max={layout.width} value={sel.x} onChange={(e) => update(sel.key, { x: Number(e.target.value) || 0 })} /></Field>
            <Field label="Down (0–1000)"><input type="number" min="0" max={layout.height} value={sel.y} onChange={(e) => update(sel.key, { y: Number(e.target.value) || 0 })} /></Field>
          </div>
        </div> : <p className="adm-muted">Tap a building on the map to edit it.</p>}
        <div className="adm-actions"><button disabled={!dirty || saving} onClick={save}>{saving ? "Saving…" : "Save world"}</button></div>
      </div>
    </div>
  </>;
}

/* ---------- Tower: the floor builder ---------- */
// Floors 1 to 100. Pick a number to edit that floor, or to build it if it is still "coming soon" in the game.
// A new floor starts as a copy of the nearest built floor below it, so climbing difficulty is easy to keep.
const SHADES = { easy: "Easy Shade", hard: "Hard Shade", master: "Master Shade" };

function TowerAdmin({ notify }) {
  const [data, setData, error] = useLoad("/admin/tower");
  const [picked, setPicked] = useState(null);
  const [form, setForm] = useState(null);
  const [busy, setBusy] = useState(false);
  const byNumber = useMemo(() => new Map((data?.floors || []).map((f) => [f.number, f])), [data]);
  const nextUnbuilt = data ? (Array.from({ length: data.maxFloors }, (_, i) => i + 1).find((n) => !byNumber.has(n)) ?? null) : null;

  function pick(number) {
    const floor = byNumber.get(number);
    setPicked(number);
    if (floor) { setForm({ ...floor, gear: [...floor.shadeGear], isNew: false }); return; }
    const below = [...byNumber.values()].filter((f) => f.number < number).sort((a, b) => b.number - a.number)[0];
    setForm({
      isNew: true, number, name: "", modifier: "", difficulty: below?.difficulty || "easy",
      shadeShield: below?.shadeShield || 0, shadeMana: below?.shadeMana || 0, gear: below ? [...below.shadeGear] : data.attributes.map(() => 0),
      playerHpPenalty: below?.playerHpPenalty || 0, rewardCoins: below?.rewardCoins || 30, rewardGems: below?.rewardGems || 0, rewardMaterials: below?.rewardMaterials || "",
      clearedBy: 0, duels: 0, wins: 0, copiedFrom: below?.number
    });
  }
  const set = (key, value) => setForm((f) => ({ ...f, [key]: value }));
  const setGear = (i, value) => setForm((f) => ({ ...f, gear: f.gear.map((g, j) => (j === i ? value : g)) }));

  async function save() {
    setBusy(true);
    try {
      const body = {
        name: form.name, difficulty: form.difficulty, modifier: form.modifier,
        shadeShield: Number(form.shadeShield) || 0, shadeMana: Number(form.shadeMana) || 0, shadeGear: form.gear.map((g) => Number(g) || 0),
        playerHpPenalty: Number(form.playerHpPenalty) || 0, rewardCoins: Number(form.rewardCoins) || 0, rewardGems: Number(form.rewardGems) || 0,
        rewardMaterials: form.rewardMaterials
      };
      const d = await call(`/admin/tower/floors/${form.number}`, { method: "PUT", body: JSON.stringify(body) });
      setData(d);
      const saved = d.floors.find((f) => f.number === form.number);
      setForm({ ...saved, gear: [...saved.shadeGear], isNew: false });
      notify(form.isNew ? `Floor ${form.number} built. Players can climb to it now.` : `Floor ${form.number} saved.`);
    } catch (e) { notify(e.message, true); }
    setBusy(false);
  }

  async function remove() {
    if (!window.confirm(`Take down floor ${form.number}? It goes back to "coming soon" in the game.`)) return;
    setBusy(true);
    try {
      const d = await call(`/admin/tower/floors/${form.number}`, { method: "DELETE" });
      setData(d);
      setForm(null); setPicked(null);
      notify(`Floor ${form.number} taken down.`);
    } catch (e) { notify(e.message, true); }
    setBusy(false);
  }

  if (error) return <p className="adm-error">{error}</p>;
  if (!data) return <p className="adm-muted">Loading…</p>;
  const startHp = form ? Math.max(6, data.maxHp - (Number(form.playerHpPenalty) || 0)) : 0;
  const materialKeys = new Set(data.materials.map((m) => m.key));
  const unknown = form ? form.rewardMaterials.split(",").map((x) => x.split(":")[0].trim().toLowerCase()).filter((k) => k && !materialKeys.has(k)) : [];
  return <>
    <div className="adm-head"><h2>Tower</h2>
      <p className="adm-muted">Build the Tower one floor at a time. Floors without a build show as "coming soon" in the game, and players cannot climb past them. First-clear rewards are paid once per player; retries pay only XP. Give a floor a picture on the Pictures tab (Tower floors).</p>
    </div>
    <div className="adm-stats small">
      <div><b>{data.floors.length}/{data.maxFloors}</b><span>Floors built</span></div>
      <div><b>{data.floors.reduce((n, f) => n + f.duels, 0).toLocaleString()}</b><span>Floor duels fought</span></div>
      <div><b>{data.floors.reduce((n, f) => n + f.clearedBy, 0).toLocaleString()}</b><span>Floors cleared</span></div>
    </div>
    <div className="adm-split">
      <div className="adm-list">
        {nextUnbuilt && <button onClick={() => pick(nextUnbuilt)}>Build floor {nextUnbuilt}</button>}
        <div className="adm-tower-grid" role="list" aria-label="Tower floors">
          {Array.from({ length: data.maxFloors }, (_, i) => i + 1).map((n) => {
            const f = byNumber.get(n);
            return <button key={n} role="listitem" className={`adm-tower-cell ${f ? `is-built is-${f.difficulty}` : ""} ${picked === n ? "on" : ""}`}
              title={f ? `Floor ${n}: ${f.name}` : `Floor ${n}: coming soon`} onClick={() => pick(n)}>{n}</button>;
          })}
        </div>
        <p className="adm-hint">Gold edge: easy · red: hard · violet: master. Grey floors are not built yet.</p>
      </div>
      <div className="adm-editor">
        {!form && <p className="adm-muted">Pick a floor to edit it, or build the next one.</p>}
        {form && <>
          <h3>Floor {form.number}{form.isNew ? " (new)" : ""}{!form.isNew && form.name ? `: ${form.name}` : ""}</h3>
          {form.isNew && form.copiedFrom && <p className="adm-hint">Started from floor {form.copiedFrom}'s Shade and rewards. Change what this floor needs.</p>}
          {!form.isNew && <div className="adm-facts small">
            <div><span>Cleared by</span><b>{form.clearedBy} players</b></div>
            <div><span>Duels fought</span><b>{form.duels}</b></div>
            <div><span>Win rate</span><b>{form.duels ? `${Math.round(form.wins * 100 / form.duels)}%` : "—"}</b></div>
            <div><span>Player starts at</span><b>{startHp} HP</b></div>
          </div>}
          <div className="adm-grid">
            <Field label="Name"><input value={form.name} maxLength={64} onChange={(e) => set("name", e.target.value)} placeholder="The Glass Stair" /></Field>
            <Field label="Shade"><select value={form.difficulty} onChange={(e) => set("difficulty", e.target.value)}>{data.difficulties.map((d) => <option key={d} value={d}>{SHADES[d] || d}</option>)}</select></Field>
            <Field label="Rule text players read" wide><textarea rows={2} maxLength={300} value={form.modifier} onChange={(e) => set("modifier", e.target.value)} placeholder="The Shade starts behind a 6-point ward." /></Field>
            <Field label="Shade's starting ward (0–20)"><input type="number" min="0" max="20" value={form.shadeShield} onChange={(e) => set("shadeShield", e.target.value)} /></Field>
            <Field label={`Shade's extra mana (0–${data.manaCap})`}><input type="number" min="0" max={data.manaCap} value={form.shadeMana} onChange={(e) => set("shadeMana", e.target.value)} /></Field>
            <Field label={`Player HP penalty (0–${data.maxPenalty})`}><input type="number" min="0" max={data.maxPenalty} value={form.playerHpPenalty} onChange={(e) => set("playerHpPenalty", e.target.value)} /></Field>
          </div>
          <h3 className="adm-sub">Shade's attribute points (0–5 each; capped in duels like a player's gear)</h3>
          <div className="adm-stat-grid">{data.attributes.map((a, i) => <Field key={a} label={a}><input type="number" min="0" max="5" value={form.gear[i] ?? 0} onChange={(e) => setGear(i, e.target.value)} /></Field>)}</div>
          <h3 className="adm-sub">First-clear rewards (paid once per player)</h3>
          <div className="adm-grid">
            <Field label="Coins"><input type="number" min="0" value={form.rewardCoins} onChange={(e) => set("rewardCoins", e.target.value)} /></Field>
            <Field label="Gems"><input type="number" min="0" value={form.rewardGems} onChange={(e) => set("rewardGems", e.target.value)} /></Field>
            <Field label="Materials (key:count, comma separated)" wide><input value={form.rewardMaterials} onChange={(e) => set("rewardMaterials", e.target.value)} placeholder="shade-silk:1, moonstone:1" /></Field>
          </div>
          {unknown.length > 0 && <p className="adm-error">Unknown material: {unknown.join(", ")}</p>}
          <p className="adm-hint">Material keys: {data.materials.map((m) => m.key).join(", ")}</p>
          <div className="adm-actions">
            <button disabled={busy || !form.name.trim()} onClick={save}>{form.isNew ? `Build floor ${form.number}` : "Save changes"}</button>
            {!form.isNew && <button className="ghost" disabled={busy || form.clearedBy > 0} title={form.clearedBy > 0 ? "Players have cleared this floor" : undefined} onClick={remove}>Take down</button>}
          </div>
        </>}
      </div>
    </div>
  </>;
}

function Field({ label, wide, children }) {
  return <label className={`adm-field ${wide ? "wide" : ""}`}><span>{label}</span>{children}</label>;
}

function Toggle({ value, onChange, disabled }) {
  return <button type="button" className={`adm-toggle ${value ? "on" : ""}`} aria-pressed={Boolean(value)} disabled={disabled} onClick={() => onChange(!value)}><i /></button>;
}

/* ---------- Pictures for everything ---------- */
// One place to give any thing in the game a picture: gear, materials, talismans, classes, Shades, floors,
// modes, crests, quests, backgrounds and more. Pictures show in the game wherever that thing appears.
function Art({ notify }) {
  const [groups, setGroups, error] = useLoad("/admin/art");
  const [kind, setKind] = useState("item");
  const [missingOnly, setMissingOnly] = useState(false);
  const [search, setSearch] = useState("");
  const [busyKey, setBusyKey] = useState("");
  const [crop, setCrop] = useState(null); // { entry, file } while the crop window is open

  function replace(entryKind, key, image) {
    setGroups((all) => all.map((g) => g.kind !== entryKind ? g : { ...g, entries: g.entries.map((e) => e.key === key ? { ...e, image } : e) }));
  }

  async function upload(entry, file) {
    if (!file) return;
    setBusyKey(entry.key);
    try {
      const body = new FormData();
      body.append("file", file);
      const saved = await call(`/admin/art/${kind}/${encodeURIComponent(entry.key)}`, { method: "POST", body });
      replace(kind, entry.key, saved.image);
      notify(`Picture saved for ${entry.name}. Players see it on their next refresh.`);
    } catch (e) { notify(e.message, true); }
    setBusyKey("");
  }

  async function remove(entry) {
    if (!window.confirm(`Remove the picture for ${entry.name}? The game goes back to showing its symbol.`)) return;
    setBusyKey(entry.key);
    try {
      await call(`/admin/art/${kind}/${encodeURIComponent(entry.key)}`, { method: "DELETE" });
      replace(kind, entry.key, "");
      notify(`Picture removed from ${entry.name}.`);
    } catch (e) { notify(e.message, true); }
    setBusyKey("");
  }

  if (error) return <p className="adm-error">{error}</p>;
  if (!groups) return <p className="adm-muted">Loading…</p>;
  const group = groups.find((g) => g.kind === kind) || groups[0];
  const q = search.trim().toLowerCase();
  const entries = group.entries.filter((e) => (!missingOnly || !e.image) && (!q || e.name.toLowerCase().includes(q) || e.key.includes(q)));
  const isScene = group.kind === "scene";
  return <>
    <div className="adm-head"><h2>Pictures</h2></div>
    <p className="adm-muted">Upload a picture for anything in the game. PNG, JPEG or WebP; {isScene ? "backgrounds up to 3 MB" : "up to 1 MB"}. Transparent PNG or WebP works best for icons. Without a picture the game shows the symbol.</p>
    <div className="adm-art-kinds">{groups.map((g) => {
      const done = g.entries.filter((e) => e.image).length;
      return <button key={g.kind} className={g.kind === group.kind ? "on" : ""} onClick={() => setKind(g.kind)}>{g.label}<small>{done}/{g.entries.length}</small></button>;
    })}</div>
    {group.hint && <p className="adm-hint">{group.hint}</p>}
    <div className="adm-filters">
      <input placeholder={`Search ${group.label.toLowerCase()}`} value={search} onChange={(e) => setSearch(e.target.value)} />
      <label className="adm-check"><input type="checkbox" checked={missingOnly} onChange={(e) => setMissingOnly(e.target.checked)} /> Only ones without a picture</label>
    </div>
    {entries.length === 0 && <p className="adm-muted">Nothing to show.</p>}
    <div className={`adm-art-grid ${isScene ? "wide" : ""}`}>{entries.map((e) => <div key={e.key} className={`adm-art-card ${e.image ? "has" : ""}`}>
      <span className={`adm-art-pic ${isScene ? "wide" : ""}`}>{e.image ? <img src={e.image} alt="" /> : <i>{e.icon}</i>}</span>
      <b>{e.name}</b>
      <small>{e.image ? "Has a picture" : "No picture yet"}</small>
      <div className="adm-art-actions">
        <label className={`adm-file ${busyKey === e.key ? "busy" : ""}`}><input type="file" accept="image/png,image/jpeg,image/webp" disabled={!!busyKey} onChange={(ev) => { const f = ev.target.files?.[0]; if (f) setCrop({ entry: e, file: f }); ev.target.value = ""; }} />{busyKey === e.key ? "Saving…" : e.image ? "Replace" : "Upload"}</label>
        {e.image && <button className="ghost" disabled={!!busyKey} onClick={() => remove(e)}>Remove</button>}
      </div>
    </div>)}</div>
    {crop && <ImageCropper file={crop.file} shape={shapeFor(group.kind, crop.entry.key)} onCancel={() => setCrop(null)} onDone={(f) => { const entry = crop.entry; setCrop(null); upload(entry, f); }} />}
  </>;
}
