// Friends list, friend requests and friend challenges.

import { useCallback, useEffect, useState } from "react";
import { openProfile, request } from "./api";
import { Avatar, formatClock } from "./ui";

export function seenText(friend) {
  if (friend.inDuel) return "In a duel";
  if (friend.online) return "Online";
  if (!friend.lastSeenAtUtc) return "Not seen yet";
  const value = friend.lastSeenAtUtc.endsWith("Z") ? friend.lastSeenAtUtc : `${friend.lastSeenAtUtc}Z`;
  const minutes = (Date.now() - new Date(value).getTime()) / 60000;
  if (minutes < 60) return `Seen ${Math.max(1, Math.round(minutes))} min ago`;
  if (minutes < 60 * 24) return `Seen ${Math.round(minutes / 60)} h ago`;
  return `Seen ${Math.round(minutes / 60 / 24)} d ago`;
}

// The Friends page: find players, answer requests, see who is online and challenge them.
export function FriendsPanel({ token, challenge, onChallenge, onCancelChallenge, onAnswerInvite, onChanged }) {
  const waitingFor = challenge?.invitee || null;
  const [left, setLeft] = useState(challenge?.expiresInSeconds || 0);
  useEffect(() => {
    if (!challenge) return;
    const end = Date.now() + (challenge.expiresInSeconds || 0) * 1000;
    const timer = setInterval(() => setLeft(Math.max(0, Math.round((end - Date.now()) / 1000))), 500);
    return () => clearInterval(timer);
  }, [challenge?.code, challenge?.expiresInSeconds]);
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  const [query, setQuery] = useState("");
  const [results, setResults] = useState(null);
  const [busy, setBusy] = useState(false);
  const [note, setNote] = useState("");

  const load = useCallback(async () => {
    try { setData(await request("/friends", {}, token)); setError(""); } catch (value) { setError(value.message); }
  }, [token]);
  useEffect(() => {
    load();
    const timer = setInterval(load, 20000);
    return () => clearInterval(timer);
  }, [load]);

  async function act(path, options, message) {
    setBusy(true);
    setNote("");
    try {
      const result = await request(path, options, token);
      setNote(result?.message || message || "");
      await load();
      onChanged?.();
      if (results) await search(query, true);
    } catch (value) { setNote(value.message); }
    setBusy(false);
  }
  async function search(term = query, quiet = false) {
    if (term.trim().length < 2) { setResults(null); return; }
    try { setResults(await request(`/friends/search?q=${encodeURIComponent(term.trim())}`, {}, token)); } catch (value) { if (!quiet) setNote(value.message); }
  }
  function remove(friend) {
    if (!window.confirm(`Remove ${friend.username} from your friends?`)) return;
    act(`/friends/${friend.id}`, { method: "DELETE" }, `${friend.username} was removed.`);
  }

  const relationButton = (player) => {
    if (player.relation === "friend") return <span className="friend-state">Friends</span>;
    if (player.relation === "sent") return <span className="friend-state">Request sent</span>;
    if (player.relation === "received") return <button disabled={busy} onClick={() => act(`/friends/requests/${player.requestId}/accept`, { method: "POST" }, `You and ${player.username} are now friends.`)}>Accept</button>;
    return <button disabled={busy} onClick={() => act("/friends/requests", { method: "POST", body: JSON.stringify({ username: player.username }) })}>Add friend</button>;
  };

  return <div className="friends">
    <section className="friends-block">
      <h3>Find mages</h3>
      <form className="friends-search" onSubmit={(event) => { event.preventDefault(); search(); }}>
        <input aria-label="Player name" placeholder="Type a player's name" value={query} maxLength={20} onChange={(event) => { setQuery(event.target.value); if (event.target.value.trim().length >= 2) search(event.target.value, true); else setResults(null); }} />
        <button disabled={query.trim().length < 2}>Search</button>
      </form>
      {results && (results.length === 0 ? <p className="muted">No player matches that name.</p> :
        <ul className="friend-list">{results.map((player) => <li key={player.id} className="friend-row">
          <button type="button" className="friend-who" onClick={() => openProfile(player.username)}><Avatar url={player.avatarUrl} name={player.username} className="friend-avatar" />
          <span className="friend-name"><b>{player.username}</b><small>Lv {player.level} · {player.className || "No class yet"} · League {player.league}</small></span></button>
          <span className="friend-row-actions">{relationButton(player)}</span>
        </li>)}</ul>)}
      {note && <p className="friends-note" role="status">{note}</p>}
    </section>

    {error && <p className="error">{error}</p>}
    {!data ? !error && <p className="muted">Loading your friends…</p> : <>
      {data.invites.length > 0 && <section className="friends-block is-invites">
        <h3>Duel invites</h3>
        <ul className="friend-list">{data.invites.map((invite) => <li key={invite.challengeId} className="friend-row">
          <Avatar url={invite.fromAvatar} name={invite.from} className="friend-avatar" />
          <span className="friend-name"><b>{invite.from}</b><small>{invite.fromClass} · challenges you to a duel</small></span>
          <span className="friend-row-actions"><button disabled={busy} onClick={() => onAnswerInvite(invite, true)}>Join duel</button><button className="secondary" disabled={busy} onClick={async () => { await onAnswerInvite(invite, false); load(); }}>Decline</button></span>
        </li>)}</ul>
      </section>}

      {data.incoming.length > 0 && <section className="friends-block">
        <h3>Friend requests <span className="count-pill">{data.incoming.length}</span></h3>
        <ul className="friend-list">{data.incoming.map((item) => <li key={item.requestId} className="friend-row">
          <button type="button" className="friend-who" onClick={() => openProfile(item.player.username)}><Avatar url={item.player.avatarUrl} name={item.player.username} className="friend-avatar" />
          <span className="friend-name"><b>{item.player.username}</b><small>Lv {item.player.level} · {item.player.className || "No class yet"} · League {item.player.league}</small></span></button>
          <span className="friend-row-actions">
            <button disabled={busy} onClick={() => act(`/friends/requests/${item.requestId}/accept`, { method: "POST" }, `You and ${item.player.username} are now friends.`)}>Accept</button>
            <button className="secondary" disabled={busy} onClick={() => act(`/friends/requests/${item.requestId}/decline`, { method: "POST" }, "Request declined.")}>Decline</button>
          </span>
        </li>)}</ul>
      </section>}

      <section className="friends-block">
        <h3>Your friends <span className="count-pill">{data.friends.length}</span></h3>
        {data.friends.length === 0 ? <p className="muted">No friends yet. Search for a player above and send them a request.</p> :
          <ul className="friend-list">{data.friends.map(({ friend, record }) => <li key={friend.id} className={`friend-row ${friend.online || friend.inDuel ? "is-online" : ""}`}>
            <button type="button" className="friend-who" onClick={() => openProfile(friend.username)}><span className="friend-avatar-wrap"><Avatar url={friend.avatarUrl} name={friend.username} className="friend-avatar" /><i className={`presence ${friend.inDuel ? "duel" : friend.online ? "on" : "off"}`} /></span>
            <span className="friend-name"><b>{friend.username}</b><small>Lv {friend.level} · {friend.className || "No class yet"} · League {friend.league} · {seenText(friend)}</small>
              <small className="friend-record">You vs them: {record.wins}W {record.losses}L{record.draws ? ` ${record.draws}D` : ""}</small></span></button>
            {waitingFor === friend.username
              ? <span className="friend-row-actions is-waiting"><span className="friend-wait-text">Invite sent · waiting {formatClock(left)}</span><button className="secondary" onClick={onCancelChallenge}>Cancel</button></span>
              : <span className="friend-row-actions">
                <button disabled={busy || friend.inDuel || !friend.className || Boolean(waitingFor)} title={friend.inDuel ? "They are in a duel right now" : waitingFor ? `You are waiting for ${waitingFor}` : undefined} onClick={() => onChallenge(friend)}>Challenge</button>
                <button className="secondary friend-remove" disabled={busy} aria-label={`Remove ${friend.username}`} onClick={() => remove(friend)}>Remove</button>
              </span>}
          </li>)}</ul>}
      </section>

      {data.outgoing.length > 0 && <section className="friends-block">
        <h3>Requests you sent</h3>
        <ul className="friend-list">{data.outgoing.map((item) => <li key={item.requestId} className="friend-row">
          <Avatar url={item.player.avatarUrl} name={item.player.username} className="friend-avatar" />
          <span className="friend-name"><b>{item.player.username}</b><small>Waiting for them to accept</small></span>
          <span className="friend-row-actions"><button className="secondary" disabled={busy} onClick={() => act(`/friends/requests/${item.requestId}`, { method: "DELETE" }, "Request cancelled.")}>Cancel</button></span>
        </li>)}</ul>
      </section>}
    </>}
  </div>;
}

/* ---------- Arena: the PvP menu, the search and the match-found popup ---------- */
export function FriendChallengeActions({ challenge, busy, onCreate, onCancel, onJoin }) {
  const [code, setCode] = useState("");
  const [left, setLeft] = useState(challenge?.expiresInSeconds || 0);
  const [copied, setCopied] = useState(false);
  const [joining, setJoining] = useState(false);
  useEffect(() => {
    if (!challenge) return undefined;
    const end = Date.now() + challenge.expiresInSeconds * 1000;
    setLeft(challenge.expiresInSeconds);
    const timer = setInterval(() => setLeft(Math.max(0, Math.round((end - Date.now()) / 1000))), 1000);
    return () => clearInterval(timer);
  }, [challenge?.code, challenge?.expiresInSeconds]);
  async function copy() {
    try { await navigator.clipboard.writeText(challenge.code); setCopied(true); setTimeout(() => setCopied(false), 1500); } catch { /* clipboard blocked: the code is on screen */ }
  }
  async function join(event) {
    event.preventDefault();
    if (code.trim().length < 6) return;
    setJoining(true);
    const ok = await onJoin(code.trim());
    setJoining(false);
    if (ok) setCode("");
  }
  if (challenge) return <div className="friend-actions is-hosting">
    <span className="friend-label">Your code</span>
    <button type="button" className="friend-code" onClick={copy} title="Copy the code">{challenge.code}</button>
    <span className="friend-wait">{copied ? "Copied!" : `Waiting for ${challenge.invitee || "your friend"} · ${formatClock(left)}`}</span>
    <button type="button" className="secondary" onClick={onCancel}>Cancel code</button>
  </div>;
  return <div className="friend-actions">
    <button type="button" onClick={onCreate} disabled={busy}>Create code</button>
    <form className="friend-join" onSubmit={join}>
      <input aria-label="Friend's code" placeholder="Enter code" maxLength={6} value={code} onChange={(event) => setCode(event.target.value.toUpperCase().replace(/[^A-Z0-9]/g, ""))} disabled={busy} />
      <button type="submit" className="secondary" disabled={busy || joining || code.length < 6}>Join</button>
    </form>
  </div>;
}
