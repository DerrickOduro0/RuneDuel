"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { announceToken, checkStatus, profileOpeners, request, screens, setFriendState, useMaintenanceState } from "./_game/api";
import { ArenaScreen, MatchFoundOverlay, SearchScreen } from "./_game/arena";
import { CodexPanel } from "./_game/codex";
import { CombatScreen } from "./_game/combat";
import { pollEvery, setLiveToken, stopLive, useLiveChange } from "./_game/live";
import { ProfilePanel } from "./_game/profile";
import { RankScreen } from "./_game/ranks";
import { BuildScreen, RealmPage } from "./_game/realm";
import { TowerScreen } from "./_game/tower";
import { MaintenanceScreen, WakeNotice } from "./_game/ui";
import { OfflineScreen, registerServiceWorker, signOutPush, syncPush, useOffline } from "./_game/pwa";
import { Auth, ClassSelection, DEFAULT_SETTINGS, FriendInviteBanner, HomeScreen, SettingsModal } from "./_game/world";

export default function Home() {
  const [screen, setScreen] = useState(screens.auth);
  const [token, setToken] = useState(null);
  const [profile, setProfile] = useState(null);
  const [classes, setClasses] = useState([]);
  const [league, setLeague] = useState(null);
  // From the address bar: ?reset=<code> from a password email, ?deleted=1 after deleting an account.
  const [resetToken, setResetToken] = useState(null);
  const [authNotice, setAuthNotice] = useState("");
  const [rankTab, setRankTab] = useState("ladder");
  const [match, setMatch] = useState({ status: "idle", opponent: null });
  const [combat, setCombat] = useState(null);
  const [realmPage, setRealmPage] = useState("characters");
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);
  const pollRef = useRef(null);
  const [settings, setSettings] = useState(DEFAULT_SETTINGS);
  const [settingsOpen, setSettingsOpen] = useState(false);
  const [codexOpen, setCodexOpen] = useState(false);
  const [matchNotice, setMatchNotice] = useState("");
  const lastMatchStatus = useRef("idle");
  // Game content (classes, runes, forms, tips, arena modes, rules) comes from the server's database.
  const [content, setContent] = useState(null);
  const [realm, setRealm] = useState(null);
  const [realmBusy, setRealmBusy] = useState(false);
  const [realmNotice, setRealmNotice] = useState("");
  const [activeDuel, setActiveDuel] = useState(null);
  // An open friend challenge code this player is hosting: { status, code, expiresInSeconds }.
  const [challenge, setChallenge] = useState(null);
  const challengePollRef = useRef(null);
  // The Tower's floors and this player's progress, loaded when its screen opens.
  const [tower, setTower] = useState(null);
  const [towerError, setTowerError] = useState("");
  const [towerBusy, setTowerBusy] = useState(false);

  const [contentError, setContentError] = useState("");
  const loadContent = useCallback(async () => {
    try {
      setContent(await request("/content"));
      setContentError("");
    } catch (value) {
      setContentError(value.status === 404
        ? "The game server is out of date. Stop the API, run dotnet build, then dotnet run."
        : "Could not load the game data from the server. Check that the API is running.");
    }
  }, []);
  useEffect(() => { loadContent(); }, [loadContent]);
  // Try again whenever the player opens the Arena without content.
  useEffect(() => { if (!content && screen === screens.arena) loadContent(); }, [screen, content, loadContent]);
  useEffect(() => {
    document.documentElement.dataset.reduceMotion = settings.reduceMotion ? "on" : "off";
    document.documentElement.dataset.compactHud = settings.compactHud ? "on" : "off";
  }, [settings]);

  // Settings are stored on the player's account, so they follow them to any device.
  async function updateSettings(next) {
    setSettings(next);
    try {
      setSettings(await request("/me/settings", { method: "PUT", body: JSON.stringify(next) }, token));
    } catch (value) {
      showError(value);
    }
  }

  async function refreshProfile(currentToken = token) {
    try { setProfile(await request("/me", {}, currentToken)); } catch {}
  }

  async function refreshActive(currentToken = token) {
    if (!currentToken) return null;
    try {
      const data = await request("/combat/active", {}, currentToken);
      setActiveDuel(data.active ? data : null);
      return data.active ? data : null;
    } catch {
      return null;
    }
  }

  useEffect(() => {
    if (token && (screen === screens.home || screen === screens.arena)) refreshActive();
  }, [screen, token]);

  // Friend challenges: pick up a code the player already has open, and keep checking until a friend joins.
  async function checkChallenge(currentToken = token) {
    const data = await request("/challenges/mine", {}, currentToken);
    if (data.status === "accepted" && data.matchId) {
      clearInterval(challengePollRef.current);
      setChallenge(null);
      await openCombat(data.matchId, currentToken);
      return;
    }
    if (data.status === "open") setChallenge(data);
    else { clearInterval(challengePollRef.current); setChallenge(null); }
  }
  function pollChallenge() {
    clearInterval(challengePollRef.current);
    // A push says when a friend takes the code, so with the live connection this is only a slow safety net.
    challengePollRef.current = pollEvery(() => checkChallenge().catch(() => {}), 1500, 10000);
  }
  useEffect(() => {
    if (!token || screen !== screens.arena) return;
    request("/challenges/mine", {}, token).then((data) => {
      if (data.status === "open") { setChallenge(data); pollChallenge(); }
      else if (data.status === "accepted" && data.matchId) openCombat(data.matchId);
    }).catch(() => {});
  }, [screen, token]);
  useEffect(() => () => clearInterval(challengePollRef.current), []);

  async function createChallenge() {
    setError("");
    try {
      setChallenge(await request("/challenges", { method: "POST" }, token));
      pollChallenge();
    } catch (value) {
      if (value.status === 409) { await refreshActive(); setNoticeToast(value.message); return; }
      showError(value);
    }
  }

  async function cancelChallenge() {
    clearInterval(challengePollRef.current);
    setChallenge(null);
    await request("/challenges/mine", { method: "DELETE" }, token).catch(showError);
  }

  async function joinChallenge(code) {
    setError("");
    try {
      const data = await request("/challenges/join", { method: "POST", body: JSON.stringify({ code }) }, token);
      clearInterval(challengePollRef.current);
      setChallenge(null);
      await openCombat(data.matchId);
      return true;
    } catch (value) {
      if (value.status === 409) await refreshActive();
      setNoticeToast(value.message || "Could not join that duel.");
      return false;
    }
  }

  // After a casual or friend duel: ask for a rematch. When both players have asked, the new duel opens.
  async function requestRematch() {
    if (!combat) return;
    setError("");
    try {
      const data = await request(`/combat/${combat.matchId}/rematch`, { method: "POST" }, token);
      if (data.rematch?.matchId) await openCombat(data.rematch.matchId);
      else setCombat(data);
    } catch (value) {
      showError(value);
    }
  }

  useEffect(() => {
    if (token && screen !== screens.auth) {
      window.localStorage.setItem("runeScreen", screen);
    }
  }, [screen, token]);

  const loadProfile = useCallback(async (currentToken = token) => {
    const data = await request("/me", {}, currentToken);
    setProfile(data);
    setClasses(await request("/classes"));
    request("/me/settings", {}, currentToken).then(setSettings).catch(() => {});
    syncPush(currentToken);
    if (data.className) {
      setScreen(screens.home);
      return;
    }

    setScreen(screens.classes);
  }, [token]);

  useEffect(() => {
    const params = new URLSearchParams(window.location.search);
    const reset = params.get("reset");
    if (params.get("deleted")) setAuthNotice("Your account has been deleted. Thanks for playing.");
    if (reset || params.get("deleted")) window.history.replaceState(null, "", window.location.pathname);
    // A reset link is for whoever opens it, so it wins over a login already saved in this browser.
    if (reset) { setResetToken(reset); return; }
    const storedToken = window.localStorage.getItem("runeToken");
    if (!storedToken) return;
    setToken(storedToken);
    loadProfile(storedToken).then(async () => {
      const savedScreen = window.localStorage.getItem("runeScreen");
      if (savedScreen === screens.combat) {
        const duel = await refreshActive(storedToken);
        if (duel) {
          await openCombat(duel.matchId, storedToken);
          return;
        }
        window.localStorage.setItem("runeScreen", screens.home);
      }
      if (savedScreen === screens.league) {
        setLeague(await request("/league", {}, storedToken));
        setScreen(screens.league);
        return;
      }
      if (savedScreen === screens.arena) {
        setScreen(screens.arena);
        return;
      }
      if (savedScreen === screens.tower) {
        await openTower(storedToken);
        return;
      }
      if (savedScreen === screens.build) {
        setScreen(screens.build);
        request("/realm", {}, storedToken).then(setRealm).catch(() => {});
        return;
      }
      if (savedScreen === screens.match) {
        const currentMatch = await request("/matchmaking/status", {}, storedToken);
        if (currentMatch.status === "ready" && currentMatch.matchId) {
          await openCombat(currentMatch.matchId, storedToken);
          return;
        }
        if (currentMatch.status === "idle") {
          setScreen(screens.arena);
          return;
        }
        setMatch(currentMatch);
        lastMatchStatus.current = currentMatch.status;
        setScreen(screens.match);
        startMatchPolling(storedToken);
      }
    }).catch((error) => {
      // Only a rejected login signs the player out. Maintenance or a sleeping server keeps them signed in for later.
      if (error?.code === "maintenance" || !(error?.status === 401 || error?.status === 403 || error?.status === 404)) return;
      window.localStorage.removeItem("runeToken");
      window.localStorage.removeItem("runeScreen");
      window.localStorage.removeItem("runeMatchId");
      setToken(null);
    });
  }, [loadProfile]);

  useEffect(() => () => clearInterval(pollRef.current), []);

  // The live connection follows the login: opened on sign-in, given each refreshed token, closed on sign-out.
  useEffect(() => { setLiveToken(token); }, [token]);
  useEffect(() => () => stopLive(), []);
  // Pushes for the search and friend codes. The duel screen listens for its own.
  useLiveChange((change) => {
    if (!token) return;
    const resync = change.kind === "resync";
    if ((change.kind === "matchmaking" || resync) && screen === screens.match) refreshMatch().catch(showError);
    if ((change.kind === "challenge" || (resync && challenge)) && screen !== screens.combat) checkChallenge().catch(() => {});
  });

  // Swap the login for a fresh one shortly after opening the game and every few hours, so an active player stays signed in.
  const signedIn = Boolean(token);
  useEffect(() => {
    if (!signedIn) return undefined;
    const renew = () => {
      const current = window.localStorage.getItem("runeToken");
      if (current) request("/auth/refresh", { method: "POST" }, current).then((data) => announceToken(data?.token)).catch(() => {});
    };
    const first = setTimeout(renew, 5000);
    const every = setInterval(renew, 6 * 60 * 60 * 1000);
    return () => { clearTimeout(first); clearInterval(every); };
  }, [signedIn]);

  // A new token from anywhere replaces the stored one; an ended session returns to the sign-in screen.
  useEffect(() => {
    const onToken = (event) => { window.localStorage.setItem("runeToken", event.detail); setToken(event.detail); };
    // Waits a moment first: a request sent just before this device got a fresh token (after a password change)
    // fails with the old one, and that must not sign this device out.
    const onEnded = (event) => setTimeout(() => {
      if (window.localStorage.getItem("runeToken") !== event.detail) return;
      clearInterval(pollRef.current);
      clearInterval(challengePollRef.current);
      window.localStorage.removeItem("runeToken");
      window.localStorage.removeItem("runeScreen");
      window.localStorage.removeItem("runeMatchId");
      setToken(null);
      setProfile(null);
      setCombat(null);
      setScreen(screens.auth);
      setError("Your session has ended. Sign in again to keep playing.");
    }, 1500);
    window.addEventListener("rune-token", onToken);
    window.addEventListener("rune-session-ended", onEnded);
    return () => { window.removeEventListener("rune-token", onToken); window.removeEventListener("rune-session-ended", onEnded); };
  }, []);

  function showError(value) {
    setError(value instanceof Error ? value.message : value);
  }

  async function startSession(newToken) {
    window.localStorage.setItem("runeToken", newToken);
    setToken(newToken);
    await loadProfile(newToken);
  }

  async function submitAuth(event, mode) {
    event.preventDefault();
    setLoading(true);
    setError("");
    const form = new FormData(event.currentTarget);
    const body = mode === "login"
      ? { identifier: form.get("identifier"), password: form.get("password") }
      : { username: form.get("username"), email: form.get("email"), password: form.get("password") };
    try {
      clearInterval(pollRef.current);
      window.localStorage.removeItem("runeScreen");
      window.localStorage.removeItem("runeMatchId");
      const data = await request(`/auth/${mode}`, { method: "POST", body: JSON.stringify(body) });
      await startSession(data.token);
    } catch (value) {
      showError(value);
    } finally {
      setLoading(false);
    }
  }

  async function chooseClass(className) {
    setLoading(true);
    setError("");
    try {
      const data = await request("/me/class", {
        method: "PUT",
        body: JSON.stringify({ className })
      }, token);
      setProfile(data);
      setScreen(screens.home);
    } catch (value) {
      showError(value);
    } finally {
      setLoading(false);
    }
  }

  async function logout() {
    setFriendState({ requests: 0, invites: [] });
    clearInterval(pollRef.current);
    if (token) {
      await signOutPush(token);
      try {
        await request("/matchmaking/queue", { method: "DELETE" }, token);
      } catch (value) {
        showError(value);
      }
    }
    window.localStorage.removeItem("runeToken");
    window.localStorage.removeItem("runeScreen");
    window.localStorage.removeItem("runeMatchId");
    setToken(null);
    setProfile(null);
    setScreen(screens.auth);
  }

  async function refreshMatch(currentToken = token) {
    const data = await request("/matchmaking/status", {}, currentToken);
    const previous = lastMatchStatus.current;
    lastMatchStatus.current = data.status;
    if (data.status === "ready" && data.matchId) {
      clearInterval(pollRef.current);
      setMatch({ status: "idle", opponent: null });
      await openCombat(data.matchId, currentToken);
      return;
    }
    if (previous === "found" && data.status === "idle") {
      clearInterval(pollRef.current);
      setMatch({ status: "idle", opponent: null });
      setMatchNotice("You did not enter the match in time, so the search was ended.");
      setScreen(screens.arena);
      return;
    }
    if (previous === "found" && data.status === "searching") {
      setMatchNotice("");
      setMatch((current) => ({ ...data, mode: data.mode || current.mode }));
      setNoticeToast("The match was not accepted by everyone. Searching again…");
      return;
    }
    setMatch((current) => ({ ...data, mode: data.mode || current.mode }));
  }

  function setNoticeToast(message) {
    setError("");
    setMatchNotice(message);
    window.setTimeout(() => setMatchNotice((current) => (current === message ? "" : current)), 4000);
  }

  function startMatchPolling(currentToken = token) {
    clearInterval(pollRef.current);
    // Each check is also the search's heartbeat, and the server drops a searcher it has not heard from for
    // QueueTimeoutSeconds (15), so even with the live connection the search checks in every 5 s.
    pollRef.current = pollEvery(() => refreshMatch(currentToken).catch(showError), 800, 5000);
  }

  function openArena() {
    setError("");
    setMatchNotice("");
    setScreen(screens.arena);
  }

  async function findMatch(mode = "ranked") {
    setError("");
    setMatchNotice("");
    lastMatchStatus.current = "searching";
    setMatch({ status: "searching", opponent: null, mode });
    setScreen(screens.match);
    try {
      await request("/matchmaking/queue", { method: "POST", body: JSON.stringify({ mode }) }, token);
      await refreshMatch();
      startMatchPolling();
    } catch (value) {
      setScreen(screens.arena);
      if (value.status === 409) {
        await refreshActive();
        setNoticeToast(value.message);
        return;
      }
      showError(value);
    }
  }

  async function acceptMatch() {
    try {
      setError("");
      const result = await request("/matchmaking/accept", { method: "POST" }, token);
      lastMatchStatus.current = "found";
      await refreshMatch();
      if (result && result.ready) await refreshMatch();
    } catch (value) {
      showError(value);
    }
  }

  async function cancelMatch() {
    clearInterval(pollRef.current);
    lastMatchStatus.current = "idle";
    await request("/matchmaking/queue", { method: "DELETE" }, token).catch(showError);
    setMatch({ status: "idle", opponent: null });
    window.localStorage.removeItem("runeMatchId");
    setScreen(screens.arena);
  }

  // Maintenance: check now and every minute. When it ends, reload the player so the game picks up where it was.
  const maintenance = useMaintenanceState();
  const offline = useOffline();
  useEffect(() => { registerServiceWorker(); }, []);
  useEffect(() => {
    checkStatus();
    const timer = setInterval(checkStatus, 60000);
    return () => clearInterval(timer);
  }, []);
  const wasDown = useRef(false);
  useEffect(() => {
    if (maintenance.maintenance) { wasDown.current = true; return; }
    // Back from maintenance: load the player again (their first load may have been refused).
    if (wasDown.current) { wasDown.current = false; if (token) loadProfile(token).catch(() => {}); }
  }, [maintenance.maintenance]);
  const [noticeHidden, setNoticeHidden] = useState("");
  const [adminSignIn, setAdminSignIn] = useState(false);

  // The profile panel (yours or another player's).
  const [profileView, setProfileView] = useState(null);
  useEffect(() => { profileOpeners.add(setProfileView); return () => profileOpeners.delete(setProfileView); }, []);

  // Android's Back gesture (and a browser's Back button) steps back inside the game instead of closing it.
  // While there is somewhere to step back to, one extra history entry sits on top; Back pops it and it is handled here.
  const backState = useRef({});
  backState.current = { screen, codexOpen, settingsOpen, profileView, openArena };
  const rootScreen = (s) => s === screens.home || s === screens.auth || s === screens.classes;
  const canGoBack = codexOpen || settingsOpen || Boolean(profileView) || !rootScreen(screen);
  const skipPop = useRef(false);
  useEffect(() => {
    const ours = window.history.state?.runeBack;
    if (canGoBack && !ours) window.history.pushState({ runeBack: true }, "");
    // Back at a top screen by tapping a button: drop the extra entry so the next Back closes the app as expected.
    if (!canGoBack && ours) { skipPop.current = true; window.history.back(); }
  }, [canGoBack]);
  useEffect(() => {
    const onPop = () => {
      if (skipPop.current) { skipPop.current = false; return; }
      const s = backState.current;
      const overlays = [s.profileView, s.codexOpen, s.settingsOpen].filter(Boolean).length;
      let stillBack;
      if (s.profileView) { setProfileView(null); stillBack = overlays > 1 || !rootScreen(s.screen); }
      else if (s.codexOpen) { setCodexOpen(false); stillBack = overlays > 1 || !rootScreen(s.screen); }
      else if (s.settingsOpen) { setSettingsOpen(false); stillBack = !rootScreen(s.screen); }
      // In a duel, Back opens (or closes) the pause menu; leaving is a choice made there.
      else if (s.screen === screens.combat) { window.dispatchEvent(new Event("rune:back")); stillBack = true; }
      // While searching for a match, Back does nothing: the Cancel button stops the search.
      else if (s.screen === screens.match) stillBack = true;
      else if (rootScreen(s.screen)) stillBack = false;
      else { setScreen(screens.home); stillBack = false; }
      if (stillBack) window.history.pushState({ runeBack: true }, "");
    };
    window.addEventListener("popstate", onPop);
    return () => window.removeEventListener("popstate", onPop);
  }, []);

  // Friends: refresh the badge and invites every 30 seconds while signed in.
  const refreshFriends = useCallback(async (currentToken = token) => {
    if (!currentToken) return;
    try { setFriendState(await request("/friends/summary", {}, currentToken)); } catch { /* the next check will try again */ }
  }, [token]);
  useEffect(() => {
    if (!token || !profile) return;
    refreshFriends();
    const timer = setInterval(() => refreshFriends(), 30000);
    return () => clearInterval(timer);
  }, [token, profile?.username, refreshFriends]);

  // Sends a duel invite to a friend, then waits in the Arena like any friend challenge.
  async function challengeFriend(friend) {
    setError("");
    try {
      // The duel opens by itself when they join (checked every few seconds, wherever the player is).
      const data = await request(`/friends/${friend.id}/challenge`, { method: "POST" }, token);
      setChallenge(data);
      pollChallenge();
    } catch (value) {
      if (value.status === 409) await refreshActive();
      setNoticeToast(value.message || "Could not send the invite.");
    }
  }

  async function answerInvite(invite, accept) {
    if (accept) {
      const ok = await joinChallenge(invite.code);
      if (!ok) await refreshFriends();
    } else {
      await request(`/friends/invites/${invite.challengeId}/decline`, { method: "POST" }, token).catch(() => {});
    }
    await refreshFriends();
  }

  // Leaves the queue and starts a practice duel against the Shade, for when nobody else is searching.
  async function shadeFromSearch(difficulty) {
    clearInterval(pollRef.current);
    lastMatchStatus.current = "idle";
    await request("/matchmaking/queue", { method: "DELETE" }, token).catch(() => {});
    setMatch({ status: "idle", opponent: null });
    window.localStorage.removeItem("runeMatchId");
    await startShade(difficulty);
  }

  async function openCombat(matchId, currentToken = token) {
    setError("");
    try {
      setCombat(await request(`/combat/${matchId}`, {}, currentToken));
      clearInterval(challengePollRef.current);
      setChallenge(null);
      window.localStorage.setItem("runeMatchId", matchId);
      window.localStorage.setItem("runeScreen", screens.combat);
      setScreen(screens.combat);
    } catch (value) {
      showError(value);
    }
  }

  async function submitCombatAction(action) {
    try {
      const data = await request(`/combat/${combat.matchId}/action`, {
        method: "POST",
        body: JSON.stringify(action)
      }, token);
      setCombat(data);
      if (data.status === "finished") {
        window.localStorage.removeItem("runeMatchId");
        await refreshProfile();
      }
      return true;
    } catch (value) {
      showError(value);
      return false;
    }
  }

  // part: "" for the round list, "replay" or "stats" for the replay viewer.
  async function loadMatchDetail(matchId, part = "") {
    try { return await request(`/matches/${matchId}${part ? `/${part}` : ""}`, {}, token); } catch { return null; }
  }

  async function loadDuelStats(last = 20) {
    return await request(`/me/duel-stats?last=${last}`, {}, token);
  }

  async function loadHistory() {
    return await request("/matches?take=20", {}, token);
  }

  async function finishTutorial(finished) {
    try {
      const data = await request("/tutorial/complete", { method: "POST", body: JSON.stringify({ finished }) }, token);
      setProfile(data.player);
      if (data.reward > 0) setNoticeToast(`Tutorial complete! +${data.reward} coins`);
    } catch (value) {
      showError(value);
    }
  }

  async function shapeDice(shapeRequest) {
    try {
      setCombat(await request(`/combat/${combat.matchId}/shape`, { method: "POST", body: JSON.stringify(shapeRequest) }, token));
      return true;
    } catch (value) {
      showError(value);
      return false;
    }
  }

  // Draft mode: ban one of the opponent's runes before turn 1.
  async function banRune(rune) {
    try {
      setCombat(await request(`/combat/${combat.matchId}/ban`, { method: "POST", body: JSON.stringify({ rune }) }, token));
      return true;
    } catch (value) {
      showError(value);
      await refreshCombat();
      return false;
    }
  }

  async function useTalisman() {
    try {
      setCombat(await request(`/combat/${combat.matchId}/talisman`, { method: "POST" }, token));
      return true;
    } catch (value) {
      showError(value);
      return false;
    }
  }

  async function refreshCombat() {
    if (!combat) return;
    try {
      const fresh = await request(`/combat/${combat.matchId}`, {}, token);
      if (fresh.rematch?.matchId && fresh.rematch.mine) { await openCombat(fresh.rematch.matchId); return; }
      setCombat(fresh);
      if (fresh.status === "finished" && combat.status !== "finished") {
        window.localStorage.removeItem("runeMatchId");
        await refreshProfile();
      }
    } catch (value) {
      if (value.status === 404) {
        window.localStorage.removeItem("runeMatchId");
        window.localStorage.setItem("runeScreen", screens.home);
        setCombat(null);
        setScreen(screens.home);
        setError("That combat is no longer available.");
        return;
      }
      showError(value);
    }
  }

  async function giveUpCombat() {
    if (!combat) return;
    setError("");
    try {
      const data = await request(`/combat/${combat.matchId}/give-up`, { method: "POST" }, token);
      setCombat(data);
      window.localStorage.removeItem("runeMatchId");
      await refreshProfile();
    } catch (value) {
      showError(value);
    }
  }

  async function claimWin() {
    if (!combat) return;
    setError("");
    try {
      setCombat(await request(`/combat/${combat.matchId}/claim-win`, { method: "POST" }, token));
      await refreshProfile();
    } catch (value) {
      showError(value);
    }
  }

  // Practice against the computer opponent. Nothing in the league or quests changes.
  async function startShade(difficulty) {
    setError("");
    try {
      const data = await request("/shade/start", { method: "POST", body: JSON.stringify({ difficulty }) }, token);
      await openCombat(data.matchId);
    } catch (value) {
      if (value.status === 409) {
        await refreshActive();
        setNoticeToast(value.message);
        return;
      }
      showError(value);
    }
  }

  // The Tower: 100 floors of Shade duels with saved progress. Fighting a floor opens its duel.
  async function loadTower(currentToken = token) {
    try {
      setTower(await request("/tower", {}, currentToken));
      setTowerError("");
    } catch (value) {
      setTowerError(value.message || "Could not load the Tower.");
    }
  }

  async function openTower(currentToken = token) {
    setError("");
    setScreen(screens.tower);
    refreshActive(currentToken);
    await loadTower(currentToken);
  }

  async function fightFloor(number) {
    setTowerBusy(true);
    setError("");
    try {
      const data = await request(`/tower/floors/${number}/start`, { method: "POST" }, token);
      await openCombat(data.matchId);
    } catch (value) {
      if (value.status === 409) await refreshActive();
      setTowerError(value.message || "The Tower could not start that floor.");
      await loadTower();
    } finally {
      setTowerBusy(false);
    }
  }

  async function continueDuel() {
    if (!activeDuel) return;
    await openCombat(activeDuel.matchId);
  }

  async function forfeitDuel() {
    if (!activeDuel) return;
    setError("");
    try {
      await request(`/combat/${activeDuel.matchId}/give-up`, { method: "POST" }, token);
      setActiveDuel(null);
      setCombat(null);
      window.localStorage.removeItem("runeMatchId");
      await refreshProfile();
      setNoticeToast("You forfeited the duel. Your opponent takes the win.");
    } catch (value) {
      showError(value);
      await refreshActive();
    }
  }

  async function loadRealm() {
    try { setRealm(await request("/realm", {}, token)); } catch (value) { showError(value); }
  }

  async function realmAction(path) {
    setRealmBusy(true);
    setError("");
    try {
      const data = await request(path, { method: "POST" }, token);
      setRealm(data);
      if (data.notice) {
        setRealmNotice(data.notice);
        window.setTimeout(() => setRealmNotice((current) => (current === data.notice ? "" : current)), 2600);
      }
      await refreshProfile();
    } catch (value) {
      showError(value);
    } finally {
      setRealmBusy(false);
    }
  }

  async function endFoundMatch(matchId) {
    setError("");
    try {
      await request(`/combat/${matchId}/give-up`, { method: "POST" }, token);
      setMatch({ status: "idle", opponent: null });
      window.localStorage.removeItem("runeMatchId");
      window.localStorage.setItem("runeScreen", screens.home);
      setScreen(screens.home);
      await loadProfile();
    } catch (value) {
      showError(value);
    }
  }

  async function openLeague(tab = "ladder") {
    setError("");
    setRankTab(typeof tab === "string" ? tab : "ladder");
    try {
      setLeague(await request("/league"));
      setScreen(screens.league);
    } catch (value) {
      showError(value);
    }
  }

  function openRealm(page) {
    if (page === "settings") { setSettingsOpen(true); return; }
    // The codex opens over whatever screen the player is on.
    if (page === "codex") { if (!content) loadContent(); setCodexOpen(true); return; }
    if (page === "arena") { openArena(); return; }
    if (page === "rankings") { openLeague(); return; }
    if (page === "halloffame") { openLeague("fame"); return; }
    if (page === "inventory" || page === "build") {
      setScreen(screens.build);
      loadRealm();
      return;
    }
    setRealmPage(page);
    setScreen(screens.realm);
    loadRealm();
  }

  async function recordResult(win) {
    setError("");
    try {
      const data = await request("/test/results", {
        method: "POST",
        body: JSON.stringify({ win })
      }, token);
      setProfile(data);
    } catch (value) {
      showError(value);
    }
  }

  async function turnWheel() {
    setError("");
    try {
      await request("/test/wheel", { method: "POST" }, token);
      await loadProfile();
      await openLeague();
    } catch (value) {
      showError(value);
    }
  }

  return (
    <main className="game-shell">
      <WakeNotice />
      {offline && <OfflineScreen />}
      {maintenance.maintenance && !profile?.isAdmin && screen !== screens.combat && !(adminSignIn && !profile) && <MaintenanceScreen state={maintenance} onLogout={profile ? () => { setAdminSignIn(false); logout(); } : null} onAdminSignIn={profile ? null : () => setAdminSignIn(true)} />}
      {maintenance.maintenance && profile?.isAdmin && <div className="maintenance-strip">Maintenance mode is on: players cannot play. <a href="/admin">Open admin</a></div>}
      {!maintenance.maintenance && maintenance.notice && noticeHidden !== maintenance.notice && <div className="maintenance-notice" role="status"><span><b>Notice</b> {maintenance.notice}</span><button className="secondary" onClick={() => setNoticeHidden(maintenance.notice)} aria-label="Hide notice">×</button></div>}
      {profile && screen !== screens.combat && screen !== screens.match && <FriendInviteBanner onAnswer={answerInvite} />}
      {profile && profileView && <ProfilePanel token={token} username={profileView.username} me={profile} onClose={() => setProfileView(null)} onChanged={() => refreshProfile()} onLogout={() => { setProfileView(null); logout(); }} />}
      <header className="game-header">
        <div className="brand-lockup"><div className="rune-crest">ᚱ</div><div><h1>Rune Duel</h1><p className="sub">The arcane arena awaits</p></div></div>
        {content?.season && <div className="season-badge">SEASON {content.season.number} <span>•</span> {content.season.title.toUpperCase()}</div>}
      </header>
      {error && <div className="message" role="alert">{error}</div>}
      {screen === screens.auth && <Auth key={resetToken ? "reset" : authNotice ? "notice" : "auth"} onSubmit={submitAuth} loading={loading} resetToken={resetToken} notice={authNotice} onSignedIn={startSession} onResetDone={() => setResetToken(null)} />}
      {screen === screens.classes && <ClassSelection classes={classes} loading={loading} onChoose={chooseClass} />}
      {screen === screens.home && profile && <HomeScreen profile={profile} content={content} duel={activeDuel} onTutorial={() => startShade("tutorial")} onSkipTutorial={() => finishTutorial(false)} onContinue={continueDuel} onForfeit={forfeitDuel} notice={matchNotice} onLogout={logout} onTower={() => openTower()} onResult={recordResult} onWheel={turnWheel} onNavigate={openRealm} />}
      {screen === screens.build && profile && <BuildScreen profile={profile} content={content} realm={realm} busy={realmBusy} notice={realmNotice} onAction={realmAction} onBack={() => setScreen(screens.home)} onNavigate={openRealm} onLogout={logout} />}
      {screen === screens.arena && profile && <ArenaScreen profile={profile} content={content} contentError={contentError} onRetryContent={loadContent} duel={activeDuel} onContinue={continueDuel} onForfeit={forfeitDuel} notice={matchNotice} onBack={() => setScreen(screens.home)} onFind={findMatch} onShade={startShade} onTower={() => openTower()} challenge={challenge} onCreateChallenge={createChallenge} onCancelChallenge={cancelChallenge} onJoinChallenge={joinChallenge} onNavigate={openRealm} onLogout={logout} />}
      {screen === screens.tower && profile && <TowerScreen profile={profile} tower={tower} error={towerError} busy={towerBusy} onFight={fightFloor} onRetry={() => loadTower()} onBack={() => setScreen(screens.home)} onHome={() => setScreen(screens.home)} onNavigate={openRealm} onLogout={logout} />}
      {screen === screens.match && <>
        <SearchScreen match={match} tips={content?.tips || []} onCancel={cancelMatch} onShade={shadeFromSearch} profile={profile} onNavigate={openRealm} onLogout={logout} />
        {match.status === "found" && <MatchFoundOverlay match={match} error={error} onAccept={acceptMatch} onDecline={cancelMatch} />}
        {matchNotice && <div className="toast" role="status">{matchNotice}</div>}
      </>}
      {screen === screens.combat && combat && <CombatScreen key={combat.matchId} settings={settings} content={content} combat={combat} onSubmit={submitCombatAction} onShape={shapeDice} onTalisman={useTalisman} onRefresh={refreshCombat} onGiveUp={giveUpCombat} onClaimWin={claimWin} onRematch={startShade} onAskRematch={requestRematch} onFindCasual={() => findMatch(combat.mode === "draft" || combat.mode === "trial" ? combat.mode : "casual")} onBan={banRune} onLoadRounds={loadMatchDetail} onTutorialEnd={finishTutorial} onTower={() => openTower()} onHome={() => { setScreen(screens.home); }} onLeague={openLeague} />}
      {screen === screens.league && profile && <RankScreen key={rankTab} initialTab={rankTab} league={league} content={content} profile={profile} loadHistory={loadHistory} loadRounds={loadMatchDetail} loadStats={loadDuelStats} onBack={() => setScreen(screens.home)} onNavigate={openRealm} onLogout={logout} />}
      {screen === screens.realm && profile && <RealmPage page={realmPage} content={content} profile={profile} classes={classes} league={league} realm={realm} busy={realmBusy} notice={realmNotice} onAction={realmAction} onBack={() => setScreen(screens.home)} onNavigate={openRealm} onLogout={logout} onLeague={openLeague} token={token} challenge={challenge} onChallengeFriend={challengeFriend} onCancelChallenge={cancelChallenge} onAnswerInvite={answerInvite} onFriendsChanged={refreshFriends} />}
      {codexOpen && <CodexPanel content={content} onClose={() => setCodexOpen(false)} />}
      {settingsOpen && profile && <SettingsModal profile={profile} token={token} settings={settings} defaults={content?.settingsDefaults} onChange={updateSettings} onClose={() => setSettingsOpen(false)} onLogout={() => { setSettingsOpen(false); logout(); }} />}
    </main>
  );
}
