// The realm pages: characters, shop and the build (equipment) screen.

import { useEffect, useState } from "react";
import { ForgePanel } from "./forge";
import { MasteryList } from "./mastery";
import { FriendsPanel } from "./friends";
import { ClassPortrait, Ico, ItemCard, MageFigure, SLOT_GLYPH, SlotTile, emptyCells, itemArt, talismanArt, touchScreen, useItemTip } from "./ui";
import { WorldBottomNav, WorldTopbar } from "./world";
import { ArtPic } from "./art";

export function RealmPage({ page, content, profile, classes, league, realm, busy, notice, onAction, onBack, onNavigate, onLogout, onLeague, token, challenge, onChallengeFriend, onCancelChallenge, onAnswerInvite, onFriendsChanged }) {
  const titles = {
    characters: ["Characters", "Study the four paths of rune magic."],
    inventory: ["Your build", "Equip gear to shape your attributes in battle."],
    shop: ["Arcane Shop", "Spend your rewards on cosmetics and relics."],
    messages: ["Messages", "Your realm correspondence."],
    quests: ["Quests", "Season goals that pay out coins and gems."],
    missions: ["Missions", "Daily challenges for active mages."],
    rewards: ["Rewards", "Claim the rewards you have earned."],
    rankings: ["Rankings", "See how you compare with the realm."],
    friends: ["Friends", "Build your circle of rival mages."],
    forge: ["The Forge", "Turn duel spoils into gear you cannot buy."],
    story: ["Story Mode", "Uncover the forgotten history of the runes."]
  };
  const [heading, subheading] = titles[page] || titles.characters;
  const questTabs = ["quests", "missions", "rewards"];
  const loading = !realm && page !== "characters" && page !== "rankings" && page !== "friends" && page !== "forge";
  const attributes = content?.attributes || [];
  const slotName = Object.fromEntries((content?.slots || []).map((slot) => [slot.key, slot.name]));
  return <section className="home-world realm-world menu-world" aria-label={`${heading} page`}>
    <WorldTopbar profile={profile} onNavigate={onNavigate} onLogout={onLogout} title={heading} eyebrow="RUNE REALM" onBack={page === "characters" ? () => onNavigate("inventory") : onBack} />
    <section className="realm-content">
      <div className="toolbar">
      <div><div className="eyebrow">RUNE REALM</div><h2>{heading}</h2><p className="muted">{subheading}</p></div>
      <div className="realm-toolbar-side">
        {realm && (page === "shop" || page === "inventory") && <div className="realm-wallet"><span><Ico name="gem" size={20} /> {realm.wallet.gems.toLocaleString()} gems</span><span><Ico name="coin" size={20} /> {realm.wallet.coins.toLocaleString()} coins</span></div>}
        <button className="secondary" onClick={onBack}>Back to home</button>
      </div>
      </div>
    {questTabs.includes(page) && <nav className="sub-tabs" aria-label="Quest types">
      {questTabs.map((item) => <button key={item} className={page === item ? "active" : ""} aria-current={page === item ? "page" : undefined} onClick={() => onNavigate(item)}>{item[0].toUpperCase() + item.slice(1)}{(realm?.objectives || []).some((o) => o.kind === item.replace(/s$/, "") && o.state === "ready") && <i className="tab-dot" aria-label="ready to claim" />}</button>)}
    </nav>}
    {notice && <div className="message" role="status">{notice}</div>}
    {loading && <p className="muted">Loading from the realm…</p>}
    {page === "characters" && <p className="muted page-note">The four paths of rune magic. Your class is set when you create your mage.</p>}
    {page === "characters" && <div className="cards">{classes.map((item) => <article className={`card class-card ${item.name.toLowerCase()}`} key={item.name}><ClassPortrait item={item} /><h3>{item.name}</h3><p className="class-playstyle">{item.playstyle}</p><p>{item.coreRule}</p><p className="rune-row">{item.runes?.map((rune) => <span key={rune.name} title={`${rune.name} — ${rune.meaning}`}>{rune.symbol}</span>)}</p><span className="muted">{item.name === profile.className ? "YOUR ACTIVE CLASS" : "AVAILABLE LORE"}</span></article>)}</div>}
    {realm && page === "shop" && <ShopPanel realm={realm} busy={busy} attributes={attributes} slotName={slotName} onAction={onAction} />}
    {realm && questTabs.includes(page) && <QuestBoard realm={realm} kind={page.replace(/s$/, "")} busy={busy} onAction={onAction} />}
    {realm && page === "messages" && <div className="letters">{realm.messages.length === 0 && <p className="muted">No letters yet.</p>}{realm.messages.map((item) => <article className={`rank-card letter ${item.read ? "is-read" : ""}`} key={item.id}><span className="eyebrow">{item.sender}</span><h3>{item.subject}</h3><p>{item.body}</p><small className="muted">{new Date(item.createdAtUtc.endsWith("Z") ? item.createdAtUtc : `${item.createdAtUtc}Z`).toLocaleString()}</small>{!item.read && <button disabled={busy} onClick={() => onAction(`/realm/messages/${item.id}/read`)}>Mark as read</button>}</article>)}</div>}
    {page === "rankings" && <div className="rank-card"><h3>League rankings</h3>{league?.leaderboard?.slice(0, 10).map((player, index) => <div className="rank-line" key={player.username}><span>#{index + 1} {player.username}</span><strong>League {player.league} · {player.points} pts</strong></div>) || <p className="muted">Open League Hall to load rankings.</p>}<button onClick={onLeague}>Open League Hall</button></div>}
    {page === "forge" && <ForgePanel token={token} attributes={attributes} slotName={slotName} />}
    {page === "friends" && <FriendsPanel token={token} challenge={challenge} onChallenge={onChallengeFriend} onCancelChallenge={onCancelChallenge} onAnswerInvite={onAnswerInvite} onChanged={onFriendsChanged} />}
    {realm && page === "story" && <div className="cards">{realm.story.chapters.map((chapter) => <article className={`card story-card ${chapter.unlocked ? "" : "is-locked"}`} key={chapter.number}><span className="eyebrow">CHAPTER {chapter.number}</span><h3>{chapter.title}</h3><p>{chapter.unlocked ? chapter.body : `Unlocks after ${chapter.unlockMatches} finished duels. You have finished ${realm.story.totalMatches}.`}</p><button disabled={busy || !chapter.unlocked || chapter.started} className={chapter.started ? "secondary" : ""} onClick={() => onAction(`/realm/story/${chapter.number}/begin`)}>{chapter.started ? "Begun" : chapter.unlocked ? "Begin chapter" : "Locked"}</button></article>)}</div>}
    </section>
    <WorldBottomNav active={page} onHome={onBack} onNavigate={onNavigate} />
  </section>;
}

/* ---------- Quests, missions and rewards: a summary with Claim all, then one row per objective ---------- */
const QUEST_ICON = { quest: "scroll", mission: "swords", reward: "trophy" };
const REPEAT_LABEL = { daily: "Daily", season: "Season", once: "One time" };
const STATE_ORDER = { ready: 0, progress: 1, claimed: 2 };

// "5h 12m", "3d 4h" or "under a minute" until a UTC time.
function timeLeft(iso, now) {
  if (!iso) return "";
  const ms = new Date(iso.endsWith("Z") ? iso : `${iso}Z`).getTime() - now;
  if (ms <= 60_000) return "under a minute";
  const mins = Math.floor(ms / 60_000), hours = Math.floor(mins / 60), days = Math.floor(hours / 24);
  if (days > 0) return `${days}d ${hours % 24}h`;
  if (hours > 0) return `${hours}h ${mins % 60}m`;
  return `${mins}m`;
}

function RewardChips({ coins, gems }) {
  return <span className="quest-reward">
    {coins > 0 && <span className="is-coin"><Ico name="coin" size={14} />{coins.toLocaleString()}</span>}
    {gems > 0 && <span className="is-gem"><Ico name="gem" size={14} />{gems.toLocaleString()}</span>}
  </span>;
}

export function QuestBoard({ realm, kind, busy, onAction }) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => { const id = setInterval(() => setNow(Date.now()), 30_000); return () => clearInterval(id); }, []);
  const all = realm.objectives || [];
  const ready = all.filter((o) => o.state === "ready");
  const readyCoins = ready.reduce((sum, o) => sum + (o.rewardCoins || 0), 0);
  const readyGems = ready.reduce((sum, o) => sum + (o.rewardGems || 0), 0);
  const list = all.filter((o) => o.kind === kind)
    .map((o, index) => ({ ...o, index, pct: Math.min(1, o.progress / Math.max(1, o.target)) }))
    .sort((a, b) => STATE_ORDER[a.state] - STATE_ORDER[b.state] || (a.state === "progress" ? b.pct - a.pct : 0) || a.index - b.index);
  const done = list.filter((o) => o.state === "claimed").length;
  const resets = realm.objectiveResets || {};
  return <div className="quest-board">
    <section className="inv-panel quest-summary" aria-label="Quest summary">
      <div className="quest-summary-text">
        <strong>{ready.length > 0 ? `${ready.length} reward${ready.length === 1 ? "" : "s"} ready` : "Nothing to claim yet"}</strong>
        {ready.length > 0 ? <RewardChips coins={readyCoins} gems={readyGems} /> : <span className="muted">Finish a goal below to earn coins and gems.</span>}
      </div>
      <div className="quest-timers">
        {resets.dailyUtc && <span><Ico name="swords" size={14} /> Daily reset in {timeLeft(resets.dailyUtc, now)}</span>}
        {resets.seasonUtc && <span><Ico name="crown" size={14} /> Season ends in {timeLeft(resets.seasonUtc, now)}</span>}
      </div>
      <button className="quest-claim-all" disabled={busy || ready.length === 0} onClick={() => onAction("/realm/objectives/claim-all")}>
        {ready.length > 0 ? `Claim all (${ready.length})` : "Claim all"}
      </button>
    </section>
    <section className="inv-panel quest-list-panel" aria-label={`${kind[0].toUpperCase()}${kind.slice(1)}s`}>
      <header className="inv-panel-head"><h3>{kind === "quest" ? "Season quests" : kind === "mission" ? "Daily missions" : "Rewards and milestones"}</h3><span className="inv-count">{done} / {list.length} done</span></header>
      {list.length === 0 && <p className="muted">Nothing here yet.</p>}
      <ul className="quest-list">
        {list.map((o) => <li key={o.key} className={`quest-row is-${o.state}`}>
          <span className="quest-icon"><ArtPic kind="quest" k={o.key} className="quest-pic" fallback={<Ico name={o.state === "claimed" ? "check" : QUEST_ICON[o.kind] || "scroll"} size={22} />} /></span>
          <div className="quest-main">
            <div className="quest-title"><h4>{o.name}</h4><span className="quest-tag">{REPEAT_LABEL[o.repeat] || ""}</span></div>
            <p className="quest-task">{o.task}</p>
            <div className="quest-progress">
              <div className="objective-bar" role="progressbar" aria-label={`${o.name} progress`} aria-valuemin={0} aria-valuemax={o.target} aria-valuenow={o.progress}><i style={{ width: `${o.pct * 100}%` }} /></div>
              <span className="quest-count">{o.progress} / {o.target}</span>
            </div>
          </div>
          <div className="quest-side">
            <RewardChips coins={o.rewardCoins} gems={o.rewardGems} />
            {o.state === "ready" && <button disabled={busy} onClick={() => onAction(`/realm/objectives/${o.key}/claim`)}>Claim</button>}
            {o.state === "claimed" && <span className="quest-done"><Ico name="check" size={14} /> Claimed</span>}
          </div>
        </li>)}
      </ul>
    </section>
  </div>;
}

/* ---------- Shop: gear and talismans as slot grids, details beside ---------- */
export const SHOP_COLUMNS = 7;

export function ShopPanel({ realm, busy, attributes, slotName, onAction }) {
  const [tab, setTab] = useState("gear");
  const [selectedKey, setSelectedKey] = useState(null);
  const [tipBind, tipLayer] = useItemTip();
  const wallet = realm.wallet;
  const gear = realm.shop || [];
  const talismans = realm.talismans || [];
  const priceOf = (item) => item.priceGems > 0 ? { text: `${item.priceGems}`, gems: true, short: wallet.gems < item.priceGems } : { text: item.priceCoins >= 1000 ? `${(item.priceCoins / 1000).toFixed(item.priceCoins % 1000 ? 1 : 0)}k` : `${item.priceCoins}`, gems: false, short: wallet.coins < item.priceCoins };
  const fullPrice = (item) => item.priceGems > 0 ? `${item.priceGems} gems` : `${(item.priceCoins ?? 0).toLocaleString()} coins`;
  const list = tab === "gear" ? gear : talismans;
  const selected = list.find((entry) => entry.key === selectedKey) || null;
  const buyPath = (entry) => tab === "gear" ? `/realm/shop/${entry.key}/buy` : `/realm/talismans/${entry.key}/buy`;
  const cardFor = (entry, withActions) => {
    const price = priceOf(entry);
    const actions = withActions && <div className="item-card-actions">
      <span className={`item-card-price ${price.short && !entry.owned ? "is-short" : ""}`}><Ico name={price.gems ? "gem" : "coin"} size={16} /> {fullPrice(entry)}</span>
      <button disabled={busy || entry.owned || price.short} className={entry.owned ? "secondary" : ""} onClick={() => onAction(buyPath(entry))}>{entry.owned ? (entry.equipped ? "Equipped" : "Owned") : price.short ? "Not enough" : "Buy"}</button>
    </div>;
    return tab === "gear"
      ? <ItemCard art={itemArt(entry)} name={entry.name} rarity={entry.rarity} typeLine={slotName[entry.kind] || entry.kind} stats={entry.stats} attributes={attributes} description={entry.description} hint={withActions ? null : `${fullPrice(entry)}${entry.owned ? " · owned" : ""}`}>{actions}</ItemCard>
      : <ItemCard art={talismanArt(entry)} name={entry.name} rarity={entry.rarity || "rare"} typeLine={`Talisman · ${entry.active ? "use in duel" : "triggers itself"}${entry.charges ? ` · ${entry.charges}× per duel` : ""}`} description={entry.effect} hint={withActions ? null : `${fullPrice(entry)}${entry.owned ? " · owned" : ""}`}>
          {entry.drawback ? <p className="item-card-cost"><b>Cost:</b> {entry.drawback}</p> : <p className="item-card-desc">No drawback.</p>}{actions}
        </ItemCard>;
  };
  return <div className="inv-layout shop-layout">
    <section className="inv-panel" aria-label="Shop stock">
      <header className="inv-panel-head">
        <div className="inv-tabs" role="tablist">
          <button role="tab" aria-selected={tab === "gear"} className={tab === "gear" ? "is-on" : ""} onClick={() => { setTab("gear"); setSelectedKey(null); }}>Gear</button>
          <button role="tab" aria-selected={tab === "talismans"} className={tab === "talismans" ? "is-on" : ""} onClick={() => { setTab("talismans"); setSelectedKey(null); }}>Talismans</button>
        </div>
        <span className="inv-count">{list.filter((entry) => entry.owned).length} / {list.length} owned</span>
      </header>
      <div className="inv-grid" style={{ "--cols": SHOP_COLUMNS }}>
        {list.map((entry) => { const price = priceOf(entry); return <SlotTile key={entry.key} art={tab === "gear" ? itemArt(entry) : talismanArt(entry)} rarity={entry.rarity || (tab === "gear" ? "common" : "rare")}
          owned={entry.owned} equipped={entry.equipped} selected={selectedKey === entry.key} label={entry.name} name={entry.name}
          badge={entry.owned ? null : <span className={price.short ? "is-short" : ""}><Ico name={price.gems ? "gem" : "coin"} size={10} />{price.text}</span>}
          tip={tipBind(cardFor(entry, false))} onClick={() => setSelectedKey(entry.key)} />; })}
      </div>
    </section>
    <aside className="inv-panel inv-detail" aria-label="Selected item">
      {selected ? cardFor(selected, true) : <p className="muted inv-note">{touchScreen() ? "Tap an item to read it and buy it." : "Hover over an item to read it, click it to buy."} {tab === "talismans" ? "Talismans bend one rule of the duel; wear one at a time." : "Gear adds attribute bonuses while worn."}</p>}
    </aside>
    {tipLayer}
  </div>;
}

/* ---------- Character screen: equipment around the mage, backpack grid beside it ---------- */
export const EQUIP_LEFT = ["helmet", "mantle", "armor"];

export const EQUIP_RIGHT = ["sigil", "ring", "charm"];

export const BAG_COLUMNS = 6;

export function BuildScreen({ profile, content, realm, busy, notice, onAction, onBack, onNavigate, onLogout }) {
  const [filter, setFilter] = useState("all");
  const [selected, setSelected] = useState(null); // { type: "item" | "talisman", key }
  const [tab, setTab] = useState("bag");
  const [dragKind, setDragKind] = useState(null);
  const [tipBind, tipLayer] = useItemTip();
  const attributes = content?.attributes || [];
  const slotName = Object.fromEntries((content?.slots || []).map((slot) => [slot.key, slot.name]));
  const build = realm?.build;
  const inventory = realm?.inventory || [];
  const ownedTalismans = (realm?.talismans || []).filter((t) => t.owned);
  const equippedTalisman = ownedTalismans.find((t) => t.equipped);
  const bagItems = inventory.filter((item) => !item.equipped && (filter === "all" || item.kind === filter));
  const slotByKey = Object.fromEntries((build?.slots || []).map((slot) => [slot.key, slot]));
  const selItem = selected?.type === "item" ? inventory.find((item) => item.key === selected.key) : null;
  const selTalisman = selected?.type === "talisman" ? ownedTalismans.find((t) => t.key === selected.key) : null;

  const equipItem = (item) => onAction(`/realm/inventory/${item.key}/${item.equipped ? "unequip" : "equip"}`);
  const equipTalisman = (t) => onAction(t.equipped ? "/realm/talismans/unequip" : `/realm/talismans/${t.key}/equip`);
  const itemTip = (item, hint) => tipBind(<ItemCard art={itemArt(item)} name={item.name} rarity={item.rarity} typeLine={slotName[item.kind] || item.kind} stats={item.stats} attributes={attributes} description={item.description} hint={hint} />);
  const talismanTip = (t, hint) => tipBind(<ItemCard art={talismanArt(t)} name={t.name} rarity={t.rarity || "rare"} typeLine={`Talisman · ${t.active ? "use in duel" : "triggers itself"}`} description={t.effect} hint={hint}>{t.drawback ? <p className="item-card-cost"><b>Cost:</b> {t.drawback}</p> : null}</ItemCard>);

  function equipSlot(key) {
    const slot = slotByKey[key];
    const item = slot?.item ? inventory.find((entry) => entry.key === slot.item.key) || { ...slot.item, equipped: true } : null;
    const isTarget = dragKind && dragKind === key;
    return <div className={`equip-slot ${isTarget ? "is-target" : ""}`} key={key}
      onDragOver={(event) => { if (dragKind === key) event.preventDefault(); }}
      onDrop={(event) => { event.preventDefault(); const dropped = inventory.find((entry) => entry.key === event.dataTransfer.getData("text/plain")); setDragKind(null); if (dropped && dropped.kind === key && !busy) equipItem(dropped); }}>
      {item
        ? <SlotTile art={itemArt(item)} rarity={item.rarity} equipped label={`${slot.name}: ${item.name}`} selected={selected?.key === item.key}
            tip={itemTip(item, "Double-click to take off")} onClick={() => { setSelected({ type: "item", key: item.key }); setTab("bag"); }} onDoubleClick={() => !busy && equipItem({ ...item, equipped: true })}
            drag={{ draggable: true, onDragStart: (event) => { event.dataTransfer.setData("text/plain", `off:${item.key}`); }, onDragEnd: () => setDragKind(null) }} />
        : <button type="button" className="slot-tile is-empty" aria-label={`${slotName[key] || key}: empty`} onClick={() => { setFilter(key); setTab("bag"); }}>
            <span className="slot-empty-glyph">{SLOT_GLYPH[key] || "+"}</span>
          </button>}
      <small>{slotName[key] || key}</small>
    </div>;
  }

  return <section className="home-world build-world menu-world" aria-label="Character and inventory">
    <WorldTopbar profile={profile} onNavigate={onNavigate} onLogout={onLogout} title="Character" eyebrow="YOUR MAGE" onBack={onBack} />
    <section className="arena-content build-content">
      {notice && <div className="toast build-toast" role="status">{notice}</div>}
      {!realm && <p className="muted">Loading your gear…</p>}
      {realm && !build && <div className="message" role="alert">The game server is out of date, so your build cannot load.</div>}
      {build && <div className="inv-layout">
        <section className="inv-panel equip-panel" aria-label="Equipment">
          <header className="inv-panel-head"><h3>Equipment</h3><button type="button" className="inv-link" onClick={() => onNavigate("characters")}>{profile.className} ›</button></header>
          <div className="equip-stage">
            <div className="equip-col">{EQUIP_LEFT.map(equipSlot)}</div>
            <div className="equip-figure"><MageFigure cls={profile.className} /></div>
            <div className="equip-col">{EQUIP_RIGHT.map(equipSlot)}</div>
          </div>
          <div className="equip-row">
            {equipSlot("frame")}
            <div className="equip-slot">
              {equippedTalisman
                ? <SlotTile art={talismanArt(equippedTalisman)} rarity={equippedTalisman.rarity || "rare"} equipped label={`Talisman: ${equippedTalisman.name}`} selected={selected?.key === equippedTalisman.key}
                    tip={talismanTip(equippedTalisman, "Double-click to take off")} onClick={() => { setSelected({ type: "talisman", key: equippedTalisman.key }); setTab("talismans"); }} onDoubleClick={() => !busy && equipTalisman(equippedTalisman)} />
                : <button type="button" className="slot-tile is-empty" aria-label="Talisman: empty" onClick={() => setTab("talismans")}><span className="slot-empty-glyph">ᛟ</span></button>}
              <small>Talisman</small>
            </div>
          </div>
          <div className="equip-stats">
            {attributes.map((item) => { const active = build.active[item.key] || 0; return <span key={item.key} className={`equip-stat stat-${item.key} ${active ? "is-on" : ""}`} title={`${item.name}: ${item.effect}`}><b>{item.icon}</b>{item.name}<em>{active}/{item.cap}</em></span>; })}
          </div>
        </section>

        <section className="inv-panel bag-panel-v2" aria-label="Backpack"
          onDragOver={(event) => event.preventDefault()}
          onDrop={(event) => { const data = event.dataTransfer.getData("text/plain"); if (data.startsWith("off:")) { const item = inventory.find((entry) => entry.key === data.slice(4)); if (item && !busy) equipItem({ ...item, equipped: true }); } }}>
          <header className="inv-panel-head">
            <div className="inv-tabs" role="tablist">
              <button role="tab" aria-selected={tab === "bag"} className={tab === "bag" ? "is-on" : ""} onClick={() => setTab("bag")}>Backpack</button>
              <button role="tab" aria-selected={tab === "talismans"} className={tab === "talismans" ? "is-on" : ""} onClick={() => setTab("talismans")}>Talismans</button>
              <button role="tab" aria-selected={tab === "attributes"} className={tab === "attributes" ? "is-on" : ""} onClick={() => setTab("attributes")}>Attributes</button>
              <button role="tab" aria-selected={tab === "mastery"} className={tab === "mastery" ? "is-on" : ""} onClick={() => setTab("mastery")}>Mastery</button>
            </div>
            {tab === "bag" && <span className="inv-count">{inventory.filter((item) => !item.equipped).length} items</span>}
          </header>

          {tab === "bag" && <>
            <div className="inv-filters" role="group" aria-label="Show slot">
              <button className={filter === "all" ? "is-on" : ""} onClick={() => setFilter("all")}>All</button>
              {(content?.slots || []).map((slot) => <button key={slot.key} className={filter === slot.key ? "is-on" : ""} onClick={() => setFilter(slot.key)} title={slot.name}>{SLOT_GLYPH[slot.key] || ""} {slot.name}</button>)}
            </div>
            <div className="inv-grid" style={{ "--cols": BAG_COLUMNS }}>
              {bagItems.map((item) => <SlotTile key={item.key} art={itemArt(item)} rarity={item.rarity} label={item.name} name={item.name} selected={selected?.key === item.key}
                tip={itemTip(item, "Double-click or drag onto your mage to equip")} onClick={() => setSelected({ type: "item", key: item.key })} onDoubleClick={() => !busy && equipItem(item)}
                drag={{ draggable: true, onDragStart: (event) => { event.dataTransfer.setData("text/plain", item.key); setDragKind(item.kind); }, onDragEnd: () => setDragKind(null) }} />)}
            </div>
            {bagItems.length === 0 && <p className="muted inv-note">Nothing in your bag{filter !== "all" ? " for this slot" : ""}. Everything you own is worn. <button type="button" className="inv-link" onClick={() => onNavigate("shop")}>Visit the Market ›</button></p>}
          </>}

          {tab === "talismans" && <>
            <div className="inv-grid" style={{ "--cols": BAG_COLUMNS }}>
              {ownedTalismans.map((t) => <SlotTile key={t.key} art={talismanArt(t)} rarity={t.rarity || "rare"} equipped={t.equipped} label={t.name} name={t.name} selected={selected?.key === t.key}
                tip={talismanTip(t, t.equipped ? "Double-click to take off" : "Double-click to equip")} onClick={() => setSelected({ type: "talisman", key: t.key })} onDoubleClick={() => !busy && equipTalisman(t)} />)}
            </div>
            {ownedTalismans.length === 0 && <p className="muted inv-note">No talismans yet. Each one bends one rule of the duel. <button type="button" className="inv-link" onClick={() => onNavigate("shop")}>Visit the shop ›</button></p>}
          </>}

          {tab === "attributes" && <div className="bag-attributes">
            {attributes.map((item) => {
              const total = build.totals[item.key] || 0;
              const active = build.active[item.key] || 0;
              return <div className="attr-row" key={item.key}>
                <span className={`attr-icon stat-${item.key}`}>{item.icon}</span>
                <div className="attr-body">
                  <div className="attr-head"><b>{item.name}</b><span>{active} / {item.cap}</span></div>
                  <div className="attr-bar">{Array.from({ length: item.cap }).map((_, index) => <i key={index} className={index < active ? "on" : ""} />)}</div>
                  <small>{item.effect}{total > item.cap ? ` · ${total - item.cap} over the cap does nothing` : ""}</small>
                </div>
              </div>;
            })}
          </div>}

          {tab === "mastery" && <div className="bag-attributes">
            {realm.mastery ? <MasteryList mastery={realm.mastery} /> : <p className="muted inv-note">Mastery is not available on this server yet.</p>}
            <p className="muted inv-note">Ranked, casual and friend duels with a class raise its mastery. Wins count more; the Shade does not count.</p>
          </div>}

          {tab !== "attributes" && tab !== "mastery" && <div className="inv-detail">
            {selItem && <ItemCard art={itemArt(selItem)} name={selItem.name} rarity={selItem.rarity} typeLine={slotName[selItem.kind] || selItem.kind} stats={selItem.stats} attributes={attributes} description={selItem.description}>
              {!Object.values(selItem.stats || {}).some(Boolean) && <p className="item-card-desc">Cosmetic. No attribute bonus.</p>}
              <div className="item-card-actions">{selItem.equipped
                ? <button className="secondary" disabled={busy} onClick={() => equipItem(selItem)}>Take off</button>
                : <button disabled={busy} onClick={() => equipItem(selItem)}>Equip</button>}</div>
            </ItemCard>}
            {selTalisman && <ItemCard art={talismanArt(selTalisman)} name={selTalisman.name} rarity={selTalisman.rarity || "rare"} typeLine="Talisman" description={selTalisman.effect}>
              {selTalisman.drawback && <p className="item-card-cost"><b>Cost:</b> {selTalisman.drawback}</p>}
              <div className="item-card-actions">{selTalisman.equipped
                ? <button className="secondary" disabled={busy} onClick={() => equipTalisman(selTalisman)}>Take off</button>
                : <button disabled={busy} onClick={() => equipTalisman(selTalisman)}>Equip</button>}</div>
            </ItemCard>}
            {!selItem && !selTalisman && <p className="muted inv-note">{touchScreen() ? "Tap an item to see it here, then tap Equip." : "Select an item to see it here. Double-click equips; you can also drag gear onto your mage."}</p>}
          </div>}
        </section>
      </div>}
    </section>
    {tipLayer}
    <WorldBottomNav active="inventory" onHome={onBack} onNavigate={onNavigate} />
  </section>;
}
