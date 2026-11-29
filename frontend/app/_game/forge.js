// The Forge: crafting and salvage.

import { useCallback, useEffect, useState } from "react";
import { request } from "./api";
import { ArtPic } from "./art";
import { Ico, ItemCard, SlotTile, emptyCells, itemArt, talismanArt, useItemTip } from "./ui";

// The Forge: craft gear and talismans from Rune Dust and Ember Shards, or salvage what you do not use.
export const SOURCE_LABEL = { duel: "Duels", exploration: "Exploration", dungeon: "Dungeons" };

export const FORGE_COLUMNS = 7;

export const materialArt = (m) => <span className="tile-art mat-art"><ArtPic kind="material" k={m.key} fallback={m.icon} /></span>;

export function MaterialCard({ material, hint }) {
  return <ItemCard art={materialArt(material)} name={material.name} rarity={material.rarity} typeLine="Material" description={material.description} hint={hint}>
    <p className="item-card-desc"><b className="item-card-label">You have</b> {material.count ?? 0}</p>
    {material.sources?.length > 0 && <div className="mat-sources">{material.sources.map((s) => <span key={s.key} className={s.live ? "is-live" : ""}>{SOURCE_LABEL[s.key] || s.key}{s.live ? "" : " · soon"}</span>)}</div>}
    {material.hint && <p className="item-card-desc">{material.hint}</p>}
  </ItemCard>;
}

// One ingredient line: the material, how many you have and how many it needs.
export function IngredientRow({ ing, materials, tipBind }) {
  const m = materials.find((x) => x.key === ing.key) || { ...ing, count: ing.have };
  const ok = ing.have >= ing.need;
  return <li className={`ing-row ${ok ? "is-ok" : "is-short"}`} {...(tipBind ? tipBind(<MaterialCard material={m} />) : {})}>
    <span className={`ing-icon rarity-${ing.rarity}`}><ArtPic kind="material" k={ing.key} fallback={ing.icon} /></span>
    <span className="ing-name">{ing.name}</span>
    <span className="ing-count"><b>{ing.have}</b>/{ing.need}</span>
  </li>;
}

export function ForgePanel({ token, attributes, slotName, onChanged }) {
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  const [tab, setTab] = useState("craft");
  const [busy, setBusy] = useState(false);
  const [note, setNote] = useState("");
  const [filter, setFilter] = useState("all");
  const [selectedKey, setSelectedKey] = useState(null);
  const [tipBind, tipLayer] = useItemTip();
  const load = useCallback(async () => {
    try { setData(await request("/forge", {}, token)); setError(""); } catch (value) { setError(value.message); }
  }, [token]);
  useEffect(() => { load(); }, [load]);

  async function craft(recipe) {
    setBusy(true); setNote("");
    try {
      setData(await request(`/forge/craft/${recipe.key}`, { method: "POST" }, token));
      setNote(`Forged ${recipe.result.name}! Find it on the Character screen.`);
      onChanged?.();
    } catch (value) { setNote(value.message); }
    setBusy(false);
  }
  async function salvage(entry) {
    const value = entry.gives.map((g) => `${g.count} ${g.name}`).join(", ");
    if (!window.confirm(`Salvage ${entry.name} for ${value}? It will be gone from your collection.`)) return;
    setBusy(true); setNote("");
    try {
      const result = await request("/forge/salvage", { method: "POST", body: JSON.stringify({ type: entry.type, key: entry.key }) }, token);
      setData(result.forge); setSelectedKey(null);
      setNote(`Salvaged ${entry.name}: +${value}.`);
      onChanged?.();
    } catch (failure) { setNote(failure.message); }
    setBusy(false);
  }

  if (error) return <p className="error">{error}</p>;
  if (!data) return <p className="muted">Heating the Forge…</p>;
  const materials = data.materials || [];
  const recipes = data.recipes.filter((r) => filter === "all" || (filter === "talisman" ? r.result.type === "talisman" : r.result.type === "item"));
  const resultArt = (r) => r.type === "item" ? itemArt({ key: r.key, icon: r.icon, image: r.imageUrl || "" }) : talismanArt(r);
  const typeLine = (r) => r.type === "item" ? (slotName[r.kind] || r.kind) : "Talisman";
  const switchTab = (next) => { setTab(next); setSelectedKey(null); };

  const recipeCard = (recipe, withActions) => {
    const r = recipe.result;
    const locked = data.level < recipe.minLevel;
    return <ItemCard art={resultArt(r)} name={r.name} rarity={r.rarity} typeLine={typeLine(r)} stats={r.type === "item" ? r.stats : null} attributes={attributes} description={r.description}
      hint={withActions ? null : recipe.owned ? "Already forged" : recipe.canCraft ? "Ready to forge" : `Needs ${recipe.missing.slice(0, 2).join(", ")}${recipe.missing.length > 2 ? "…" : ""}`}>
      {r.type === "talisman" && r.cost && <p className="item-card-cost"><b>Cost:</b> {r.cost}</p>}
      <ul className="ing-list">
        {recipe.ingredients.map((ing) => <IngredientRow key={ing.key} ing={ing} materials={materials} tipBind={withActions ? tipBind : null} />)}
        {recipe.coins > 0 && <li className={`ing-row ${data.coins >= recipe.coins ? "is-ok" : "is-short"}`}><span className="ing-icon"><Ico name="coin" size={14} /></span><span className="ing-name">Coins</span><span className="ing-count"><b>{data.coins}</b>/{recipe.coins}</span></li>}
        {recipe.minLevel > 1 && <li className={`ing-row ${locked ? "is-short" : "is-ok"}`}><span className="ing-icon">★</span><span className="ing-name">Level</span><span className="ing-count"><b>{data.level}</b>/{recipe.minLevel}</span></li>}
      </ul>
      {withActions && <div className="item-card-actions"><button disabled={busy || !recipe.canCraft} className={recipe.canCraft ? "" : "secondary"} onClick={() => craft(recipe)}>
        {recipe.owned ? "Owned" : locked ? `Reach level ${recipe.minLevel}` : recipe.canCraft ? "Forge" : "Missing materials"}
      </button></div>}
    </ItemCard>;
  };

  const selectedRecipe = tab === "craft" ? recipes.find((r) => r.key === selectedKey) : null;
  const selectedMaterial = tab === "materials" ? materials.find((m) => m.key === selectedKey) : null;
  const selectedSalvage = tab === "salvage" ? data.salvage.find((e) => `${e.type}-${e.key}` === selectedKey) : null;
  const held = materials.filter((m) => m.count > 0);

  return <div className="inv-layout shop-layout forge-layout">
    <section className="inv-panel" aria-label="The Forge">
      <header className="inv-panel-head">
        <div className="inv-tabs" role="tablist">
          <button role="tab" aria-selected={tab === "craft"} className={tab === "craft" ? "is-on" : ""} onClick={() => switchTab("craft")}>Craft</button>
          <button role="tab" aria-selected={tab === "materials"} className={tab === "materials" ? "is-on" : ""} onClick={() => switchTab("materials")}>Materials</button>
          <button role="tab" aria-selected={tab === "salvage"} className={tab === "salvage" ? "is-on" : ""} onClick={() => switchTab("salvage")}>Salvage{data.salvage.length ? ` ${data.salvage.length}` : ""}</button>
        </div>
        {tab === "craft" && <div className="inv-filters is-inline" role="group" aria-label="Show">
          {[["all", "All"], ["item", "Gear"], ["talisman", "Talismans"]].map(([key, label]) => <button key={key} className={filter === key ? "is-on" : ""} onClick={() => setFilter(key)}>{label}</button>)}
        </div>}
        {tab === "materials" && <span className="inv-count">{held.length} / {materials.length} kinds</span>}
      </header>
      {note && <p className="forge-note" role="status">{note}</p>}

      {tab === "craft" && <div className="inv-grid" style={{ "--cols": FORGE_COLUMNS }}>
        {recipes.map((recipe) => <SlotTile key={recipe.key} art={resultArt(recipe.result)} rarity={recipe.result.rarity} owned={recipe.owned} locked={data.level < recipe.minLevel}
          selected={selectedKey === recipe.key} label={recipe.result.name} tip={tipBind(recipeCard(recipe, false))} onClick={() => setSelectedKey(recipe.key)}
          badge={!recipe.owned && recipe.canCraft ? <span className="is-ready">Ready</span> : null} />)}
        {Array.from({ length: emptyCells(recipes.length, FORGE_COLUMNS, 21) }).map((_, index) => <span key={`e${index}`} className="slot-tile is-blank" aria-hidden="true" />)}
      </div>}

      {tab === "materials" && <div className="inv-grid" style={{ "--cols": FORGE_COLUMNS }}>
        {materials.map((m) => <SlotTile key={m.key} art={materialArt(m)} rarity={m.rarity} selected={selectedKey === m.key} label={`${m.name}: ${m.count}`} locked={m.count === 0}
          tip={tipBind(<MaterialCard material={m} />)} onClick={() => setSelectedKey(m.key)} badge={m.count > 0 ? <span className="is-count">{m.count}</span> : null} />)}
        {Array.from({ length: emptyCells(materials.length, FORGE_COLUMNS, 21) }).map((_, index) => <span key={`e${index}`} className="slot-tile is-blank" aria-hidden="true" />)}
      </div>}

      {tab === "salvage" && <>
        <div className="inv-grid" style={{ "--cols": FORGE_COLUMNS }}>
          {data.salvage.map((entry) => { const k = `${entry.type}-${entry.key}`; return <SlotTile key={k} art={entry.type === "item" ? itemArt({ key: entry.key, icon: entry.icon, image: entry.imageUrl || "" }) : talismanArt(entry)} rarity={entry.rarity}
            selected={selectedKey === k} label={entry.name} tip={tipBind(<ItemCard art={entry.type === "item" ? itemArt({ key: entry.key, icon: entry.icon, image: entry.imageUrl || "" }) : talismanArt(entry)} name={entry.name} rarity={entry.rarity} typeLine={entry.type === "item" ? (slotName[entry.kind] || entry.kind) : "Talisman"} description={entry.description} hint={`Salvage for ${entry.gives.map((g) => `${g.count} ${g.name}`).join(", ")}`} />)}
            onClick={() => setSelectedKey(k)} />; })}
          {Array.from({ length: emptyCells(data.salvage.length, FORGE_COLUMNS, 14) }).map((_, index) => <span key={`e${index}`} className="slot-tile is-blank" aria-hidden="true" />)}
        </div>
        {data.salvage.length === 0 && <p className="muted inv-note">Gear and talismans you own but are not wearing show here. Starter gear cannot be salvaged.</p>}
      </>}
    </section>

    <aside className="inv-panel inv-detail" aria-label="Selected">
      {selectedRecipe && recipeCard(selectedRecipe, true)}
      {selectedMaterial && <MaterialCard material={selectedMaterial} />}
      {selectedSalvage && <ItemCard art={selectedSalvage.type === "item" ? itemArt({ key: selectedSalvage.key, icon: selectedSalvage.icon, image: selectedSalvage.imageUrl || "" }) : talismanArt(selectedSalvage)} name={selectedSalvage.name} rarity={selectedSalvage.rarity} typeLine={selectedSalvage.type === "item" ? (slotName[selectedSalvage.kind] || selectedSalvage.kind) : "Talisman"} description={selectedSalvage.description}>
        <p className="item-card-desc"><b className="item-card-label">Breaks down into</b></p>
        <ul className="ing-list">{selectedSalvage.gives.map((g) => <li key={g.key} className="ing-row is-ok"><span className="ing-icon"><ArtPic kind="material" k={g.key} fallback={g.icon} /></span><span className="ing-name">{g.name}</span><span className="ing-count"><b>+{g.count}</b></span></li>)}</ul>
        <div className="item-card-actions"><button className="secondary" disabled={busy} onClick={() => salvage(selectedSalvage)}>Salvage</button></div>
      </ItemCard>}
      {!selectedRecipe && !selectedMaterial && !selectedSalvage && <div className="inv-note">
        {tab === "craft" && <p className="muted">Pick a recipe to see what it needs. Gather materials from duels now; exploration and dungeons will drop the rarer ones.</p>}
        {tab === "materials" && <p className="muted">Your materials. Hover one to see where it is found.</p>}
        {tab === "salvage" && <p className="muted">Break spare gear and talismans back into materials.</p>}
      </div>}
    </aside>
    {tipLayer}
  </div>;
}
