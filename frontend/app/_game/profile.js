// Player profile panel: picture, motto, record, password and sessions.

import { useEffect, useRef, useState } from "react";
import { announceToken, request } from "./api";
import { signed } from "./ranks";
import { Avatar } from "./ui";
import { MasteryList } from "./mastery";

// Crops a picture to a centred square and shrinks it to 256 x 256, so uploads stay small whatever the phone camera produced.
export async function squareAvatar(file) {
  const url = URL.createObjectURL(file);
  try {
    const image = await new Promise((resolve, reject) => { const img = new Image(); img.onload = () => resolve(img); img.onerror = () => reject(new Error("That file is not a picture we can read.")); img.src = url; });
    const side = Math.min(image.naturalWidth, image.naturalHeight);
    const canvas = document.createElement("canvas");
    canvas.width = 256; canvas.height = 256;
    const context = canvas.getContext("2d");
    context.imageSmoothingQuality = "high";
    context.drawImage(image, (image.naturalWidth - side) / 2, (image.naturalHeight - side) / 2, side, side, 0, 0, 256, 256);
    const toBlob = (type, quality) => new Promise((resolve) => canvas.toBlob(resolve, type, quality));
    // WebP where the browser can make it, otherwise JPEG.
    let blob = await toBlob("image/webp", 0.86);
    if (!blob || blob.type !== "image/webp") blob = await toBlob("image/jpeg", 0.88);
    return blob;
  } finally { URL.revokeObjectURL(url); }
}

export function recordText(r) {
  if (!r?.played) return "No duels yet";
  return `${r.wins}W · ${r.losses}L${r.draws ? ` · ${r.draws}D` : ""}`;
}

export function sinceText(value) {
  if (!value) return "—";
  return new Date(value.endsWith?.("Z") ? value : `${value}Z`).toLocaleDateString([], { year: "numeric", month: "long", day: "numeric" });
}

// The profile panel: an overview of an account. Your own adds the picture, motto and account settings.
export function ProfilePanel({ token, username, me, onClose, onChanged, onLogout }) {
  const own = !username || username.toLowerCase() === me.username.toLowerCase();
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [note, setNote] = useState("");
  const [motto, setMotto] = useState("");
  const [editingMotto, setEditingMotto] = useState(false);
  const [passwords, setPasswords] = useState({ current: "", next: "" });
  const [showPassword, setShowPassword] = useState(false);
  const [deleting, setDeleting] = useState(false);
  const [deletePassword, setDeletePassword] = useState("");
  const [reporting, setReporting] = useState(false);
  const [report, setReport] = useState({ reason: "", note: "" });
  const fileRef = useRef(null);

  useEffect(() => {
    const path = own ? "/me/profile" : `/players/${encodeURIComponent(username)}/profile`;
    request(path, {}, token).then((d) => { setData(d); setMotto(d.motto || ""); }).catch((e) => setError(e.message));
  }, [own, username, token]);
  useEffect(() => {
    const onKey = (event) => { if (event.key === "Escape") onClose(); };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [onClose]);

  async function run(work, done) {
    setBusy(true); setNote("");
    try { const result = await work(); if (result) setData(result); if (done) setNote(done); onChanged?.(); } catch (e) { setNote(e.message); }
    setBusy(false);
  }
  async function upload(file) {
    if (!file) return;
    await run(async () => {
      const blob = await squareAvatar(file);
      const body = new FormData();
      body.append("file", blob, blob.type === "image/webp" ? "avatar.webp" : "avatar.jpg");
      const response = await fetch("/api/v1/me/avatar", { method: "POST", body, headers: { Authorization: `Bearer ${token}` } });
      const result = await response.json().catch(() => ({}));
      if (!response.ok) throw new Error(result.error?.message || "Could not upload that picture.");
      return result;
    }, "Picture updated.");
  }

  const p = data?.progress;
  const xpShare = p ? (p.maxLevel ? 100 : Math.min(100, (p.xp / Math.max(1, p.xpToNext)) * 100)) : 0;
  const tile = (label, value, sub) => <div className="profile-tile"><span>{label}</span><b>{value}</b>{sub && <small>{sub}</small>}</div>;

  return <div className="profile-overlay" role="dialog" aria-modal="true" aria-label={own ? "Your profile" : `${username}'s profile`} onClick={(event) => { if (event.target === event.currentTarget) onClose(); }}>
    <div className="profile-panel">
      <button type="button" className="profile-close" onClick={onClose} aria-label="Close">×</button>
      {error && <p className="error">{error}</p>}
      {!data ? !error && <p className="muted">Loading profile…</p> : <>
        <header className="profile-head">
          <div className="profile-avatar-wrap">
            <span className="profile-avatar-ring"><Avatar url={data.avatarUrl} name={data.username} size={108} className="profile-avatar" /><b className="level-badge big">{p.level}</b></span>
            {own && <button type="button" className="profile-avatar-edit" disabled={busy} onClick={() => fileRef.current?.click()}>{data.avatarUrl ? "Change" : "Add picture"}</button>}
            {own && <input ref={fileRef} type="file" accept="image/*" style={{ display: "none" }} aria-hidden="true" tabIndex={-1} onChange={(event) => { upload(event.target.files?.[0]); event.target.value = ""; }} />}
          </div>
          <div className="profile-id">
            <h2>{data.username}</h2>
            <p className="profile-sub">{data.mastery?.title ? <b className="profile-title">{data.mastery.title}</b> : data.className || "No class yet"} · {data.league.name}</p>
            {own && editingMotto
              ? <form className="profile-motto-edit" onSubmit={(event) => { event.preventDefault(); run(() => request("/me/profile", { method: "PUT", body: JSON.stringify({ motto }) }, token), "Motto saved.").then(() => setEditingMotto(false)); }}>
                  <input value={motto} maxLength={60} autoFocus placeholder="A line about you (60 characters)" onChange={(event) => setMotto(event.target.value)} />
                  <button disabled={busy}>Save</button><button type="button" className="secondary" onClick={() => { setMotto(data.motto || ""); setEditingMotto(false); }}>Cancel</button>
                </form>
              : <p className="profile-motto">{data.motto ? `“${data.motto}”` : own ? <span className="muted">No motto yet.</span> : null}
                  {own && <button type="button" className="link-button" onClick={() => setEditingMotto(true)}>{data.motto ? "Edit" : "Write one"}</button>}</p>}
            <div className="profile-level">
              <div className="profile-level-top"><b>Level {p.level}</b><span>{p.maxLevel ? "Highest level" : `${p.xp} / ${p.xpToNext} XP`}</span></div>
              <div className="profile-xp" role="progressbar" aria-valuemin={0} aria-valuemax={p.xpToNext} aria-valuenow={p.xp}><i style={{ width: `${xpShare}%` }} /></div>
              <small>{p.totalXp.toLocaleString()} XP in total. XP comes from every duel and never goes down.</small>
            </div>
          </div>
        </header>
        {note && <p className="profile-note" role="status">{note}</p>}
        {data.versus && <p className="profile-versus">You vs {data.username}: <b>{data.versus.wins}W · {data.versus.losses}L{data.versus.draws ? ` · ${data.versus.draws}D` : ""}</b></p>}

        <section className="profile-section">
          <h3>Standing</h3>
          <div className="profile-tiles">
            {tile("League", data.league.name, `${data.league.points} / ${data.league.pointsPerLeague} points`)}
            {tile("Best league", data.league.best)}
            {tile("Skill rating", data.rating, "Used for matchmaking")}
            {tile("This season", `${data.season.wins}W of ${data.season.matches}`)}
          </div>
        </section>

        <section className="profile-section">
          <h3>Record</h3>
          <div className="profile-tiles">
            {tile("All PvP duels", recordText(data.pvp), data.pvp.played ? `${data.pvp.winRate}% wins` : null)}
            {tile("Ranked", recordText(data.ranked))}
            {tile("Casual", recordText(data.casual))}
            {tile("Friend duels", recordText(data.friendDuels))}
            {tile("Against the Shade", recordText(data.practice))}
            {tile("Win streak", data.streak.current, `Best ${data.streak.best}`)}
          </div>
        </section>

        {data.mastery && <section className="profile-section">
          <h3>Class mastery</h3>
          <MasteryList mastery={data.mastery} compact />
          {data.seasonBadges?.length > 0 && <div className="profile-badges">{data.seasonBadges.map((b) => <span key={b.badgeKey} className="season-badge" title={b.badgeKey}>Season {b.season} · League {b.league}</span>)}</div>}
        </section>}

        <section className="profile-section">
          <h3>Collection</h3>
          <div className="profile-tiles">
            {tile("Friends", data.friends)}
            {tile("Items", data.itemsOwned)}
            {tile("Talismans", data.talismansOwned, data.equippedTalisman ? `Using ${data.equippedTalisman}` : "None equipped")}
            {tile("Member since", sinceText(data.memberSince))}
            {own && data.wallet && tile("Wallet", `${data.wallet.coins.toLocaleString()} coins`, `${data.wallet.gems} gems`)}
            {own && data.wallet && tile("Materials", `${(data.wallet.materials ?? 0).toLocaleString()}`, "Crafting materials held")}
          </div>
        </section>

        {own && <section className="profile-section">
          <h3>Account</h3>
          <div className="profile-account">
            <div className="profile-row"><span>Email</span><b>{data.email}</b></div>
            {data.google && <div className="profile-row"><span>Sign-in</span><b>Google{data.hasPassword ? " and password" : ""}</b></div>}
            {data.avatarUrl && <div className="profile-row"><span>Picture</span><button type="button" className="secondary" disabled={busy} onClick={() => run(() => request("/me/avatar", { method: "DELETE" }, token), "Picture removed.")}>Remove picture</button></div>}
            {!showPassword
              ? <div className="profile-row"><span>Password</span><button type="button" className="secondary" onClick={() => setShowPassword(true)}>{data.hasPassword === false ? "Set a password" : "Change password"}</button></div>
              : <form className="profile-password" onSubmit={(event) => { event.preventDefault(); run(async () => { const result = await request("/me/password", { method: "POST", body: JSON.stringify({ currentPassword: passwords.current, newPassword: passwords.next }) }, token); announceToken(result.token); setPasswords({ current: "", next: "" }); setShowPassword(false); setData({ ...data, hasPassword: true }); return null; }, data.hasPassword === false ? "Password set. You can now log in with it too." : "Password changed. Other devices have been signed out."); }}>
                  {data.hasPassword !== false && <input type="password" autoComplete="current-password" placeholder="Current password" value={passwords.current} onChange={(event) => setPasswords({ ...passwords, current: event.target.value })} />}
                  <input type="password" autoComplete="new-password" placeholder="New password (8+ characters)" value={passwords.next} onChange={(event) => setPasswords({ ...passwords, next: event.target.value })} />
                  <div className="actions"><button disabled={busy || (data.hasPassword !== false && !passwords.current) || passwords.next.length < 8}>Save password</button><button type="button" className="secondary" onClick={() => setShowPassword(false)}>Cancel</button></div>
                </form>}
            <div className="profile-row"><span>Other devices</span><button type="button" className="secondary" disabled={busy} onClick={() => run(async () => { const result = await request("/me/sessions/end-others", { method: "POST" }, token); announceToken(result.token); return null; }, "Every other device has been signed out.")}>Sign out other devices</button></div>
            <div className="profile-row"><span>Signed in as {data.username}</span><button type="button" className="secondary" onClick={onLogout}>Log out</button></div>
            <div className="profile-row profile-legal"><span><a href="/privacy" target="_blank" rel="noopener">Privacy policy</a> · <a href="/terms" target="_blank" rel="noopener">Terms</a></span></div>
            {!deleting
              ? <div className="profile-row"><span>Delete account</span><button type="button" className="secondary profile-danger" onClick={() => setDeleting(true)}>Delete account…</button></div>
              : <form className="profile-delete" onSubmit={(event) => { event.preventDefault(); run(async () => {
                    await request("/me", { method: "DELETE", body: JSON.stringify(data.hasPassword === false ? { confirm: deletePassword } : { password: deletePassword }) }, token);
                    window.localStorage.removeItem("runeToken");
                    window.localStorage.removeItem("runeScreen");
                    window.location.href = "/?deleted=1";
                    return null;
                  }); }}>
                  <p><b>This cannot be undone.</b> Your name, email, picture, motto, friends and letters are removed for good, and you lose your coins, gems, items and progress. {data.hasPassword === false ? <>Type <b>DELETE</b> to confirm.</> : "Type your password to confirm."}</p>
                  {data.hasPassword === false
                    ? <input autoComplete="off" placeholder="DELETE" value={deletePassword} onChange={(event) => setDeletePassword(event.target.value)} />
                    : <input type="password" autoComplete="current-password" placeholder="Your password" value={deletePassword} onChange={(event) => setDeletePassword(event.target.value)} />}
                  <div className="actions"><button className="profile-danger-go" disabled={busy || !deletePassword}>Delete my account</button><button type="button" className="secondary" onClick={() => { setDeleting(false); setDeletePassword(""); }}>Cancel</button></div>
                </form>}
          </div>
        </section>}

        {!own && <section className="profile-section profile-report">
          {!reporting
            ? <button type="button" className="link-button" onClick={() => { setReporting(true); setNote(""); }}>Report {data.username}</button>
            : <form onSubmit={(event) => { event.preventDefault(); run(async () => { const result = await request(`/players/${encodeURIComponent(data.username)}/report`, { method: "POST", body: JSON.stringify(report) }, token); setReporting(false); setReport({ reason: "", note: "" }); setNote(result.message); return null; }); }}>
                <h3>Report {data.username}</h3>
                <div className="profile-report-reasons" role="radiogroup" aria-label="Reason">
                  {[["name", "Rude name or motto"], ["abuse", "Abuse or harassment"], ["cheating", "Cheating"], ["other", "Something else"]].map(([key, label]) =>
                    <label key={key} className={report.reason === key ? "is-on" : ""}><input type="radio" name="report-reason" value={key} checked={report.reason === key} onChange={() => setReport({ ...report, reason: key })} />{label}</label>)}
                </div>
                <textarea maxLength={300} rows={3} placeholder="What happened? (optional)" value={report.note} onChange={(event) => setReport({ ...report, note: event.target.value })} />
                <div className="actions"><button disabled={busy || !report.reason}>Send report</button><button type="button" className="secondary" onClick={() => setReporting(false)}>Cancel</button></div>
              </form>}
        </section>}
      </>}
    </div>
  </div>;
}
