// The codex: every rule of the game in one searchable place. Opened from the duel pause menu, the Home rail
// and the Arena. All of the text comes from /api/v1/content, so the admin can edit it; nothing is written here
// except headings and labels.

import { useEffect, useMemo, useRef, useState } from "react";
import { TalismanMedal } from "./ui";
import "../codex.css";

const GROUPS = [
  ["all", "All"],
  ["basics", "Basics"],
  ["runes", "Runes"],
  ["forms", "Forms"],
  ["effects", "Effects"],
  ["classes", "Classes"],
  ["talismans", "Talismans"],
  ["league", "League"]
];

const StateTag = ({ name }) => name ? <em className={`state-tag type-${String(name).toLowerCase()}`}>{name}</em> : null;

// Turns the content into a flat list of entries. Each has a group, a heading, the text searched, and how it looks.
export function codexEntries(content) {
  if (!content) return [];
  const codex = content.codex || {};
  const section = (key) => (codex.sections || []).find((s) => s.key === key);
  const rules = content.rules || {};
  const entries = [];
  const addSection = (key, group, extra, extraText = "") => {
    const s = section(key);
    if (!s) return;
    entries.push({ id: `s-${key}`, wide: true, group, title: s.title, search: `${s.title} ${s.text} ${extraText}`, body: <><p>{s.text}</p>{extra}</> });
  };

  addSection("dice", "basics");
  const states = content.states || [];
  addSection("triangle", "basics",
    <ul className="codex-triangle">{states.map((s) => <li key={s.name}><StateTag name={s.name} /> beats <StateTag name={s.beats} /> · loses to <StateTag name={s.losesTo} /></li>)}</ul>,
    states.map((s) => `${s.name} beats ${s.beats} loses to ${s.losesTo}`).join(" "));
  addSection("reading", "basics");
  const costs = [
    ["Start of a duel", `${rules.startMana ?? 1} mana`],
    ["Gained each round", "+1 mana"],
    ["Most you can hold", `${rules.manaCap ?? 5} mana`],
    ["Reroll your rune", `${rules.rerollManaCost ?? 1} mana (Flamecaller: 1 HP)`],
    ["Choose your D8 face", `${rules.formPickCost ?? 2} mana`],
    ...(content.talismans || []).filter((t) => /^costs .*mana/i.test(t.drawback || "")).map((t) => [`Use ${t.name}`, t.drawback])
  ];
  addSection("mana", "basics",
    <dl className="codex-costs">{costs.map(([k, v]) => <div key={k}><dt>{k}</dt><dd>{v}</dd></div>)}</dl>,
    costs.flat().join(" "));
  addSection("health", "basics");

  addSection("spells", "runes");
  for (const rune of codex.runes || []) {
    const spells = rune.spells || [];
    entries.push({
      id: `r-${rune.name}`, group: "runes", title: rune.name, sub: rune.className,
      // Spell names are searchable, so "Fireball" finds Kenaz.
      search: `${rune.name} ${rune.meaning} ${rune.className} ${rune.effect} rune spell ${spells.map((sp) => `${sp.name} ${sp.form}`).join(" ")}`,
      body: <><div className="codex-rune"><span className={`codex-glyph glyph-${String(rune.className).toLowerCase()}`} aria-hidden="true">{rune.symbol}</span>
        <div><p className="codex-meaning">“{rune.meaning}”</p><p>{rune.effect}</p></div></div>
        {spells.length > 0 && <ul className="codex-spells" aria-label={`${rune.name} spells`}>
          {spells.map((sp) => <li key={sp.form}><b>{sp.name}</b><span>{sp.form}</span><StateTag name={sp.state} /></li>)}
        </ul>}</>
    });
  }

  for (const form of content.forms || []) {
    entries.push({
      id: `f-${form.name}`, group: "forms", title: form.name, sub: `D8 face ${form.face + 1}`,
      search: `${form.name} ${form.state} ${form.blurb} form d8`,
      body: <p><StateTag name={form.state} /> {form.blurb}</p>
    });
  }

  addSection("effects", "effects");
  for (const fx of codex.effects || []) {
    entries.push({
      id: `e-${fx.key}`, group: "effects", title: fx.name, sub: "Effect",
      search: `${fx.name} ${fx.text} effect status`,
      body: <p><span className={`fx-badge fx-${fx.key}`}>{fx.name}</span> {fx.text}</p>
    });
  }

  for (const c of codex.classes || []) {
    const runes = (codex.runes || []).filter((r) => r.className === c.name);
    entries.push({
      id: `c-${c.name}`, group: "classes", title: c.name, sub: c.playstyle,
      search: `${c.name} ${c.playstyle} ${c.coreRule} ${c.guide} ${runes.map((r) => r.name).join(" ")} class`,
      body: <><p className="codex-rule"><b>Rule</b> {c.coreRule}</p><p>{c.guide}</p>
        <p className="codex-runeline" aria-label="Runes">{runes.map((r) => <span key={r.name} title={`${r.name}: ${r.meaning}`}>{r.symbol}</span>)}</p></>
    });
  }

  addSection("talismans", "talismans");
  for (const t of content.talismans || []) {
    entries.push({
      id: `t-${t.key}`, group: "talismans", title: t.name, sub: [t.rarity, t.ranked === false ? "practice only" : ""].filter(Boolean).join(" · "),
      search: `${t.name} ${t.effect} ${t.drawback} ${t.rarity} talisman`,
      body: <div className="codex-talisman"><TalismanMedal talisman={t} size="sm" /><div><p>{t.effect}</p>{t.drawback && <p className="codex-drawback"><b>Cost</b> {t.drawback}</p>}</div></div>
    });
  }

  const leagues = [...(content.leagues || [])].sort((a, b) => a.number - b.number);
  addSection("league", "league",
    <ol className="codex-leagues">{leagues.map((l) => <li key={l.number}><b>{l.number}</b> {l.name}</li>)}</ol>,
    leagues.map((l) => l.name).join(" "));
  addSection("wheel", "league", rules.wheelSummary ? <p className="codex-note">{rules.wheelSummary}</p> : null, rules.wheelSummary || "");
  return entries;
}

export function CodexPanel({ content, onClose, start = "all" }) {
  const [group, setGroup] = useState(start);
  const [query, setQuery] = useState("");
  const searchRef = useRef(null);
  const entries = useMemo(() => codexEntries(content), [content]);
  // The parent re-renders often (a duel polls every 2 seconds), so keep the latest close handler in a ref
  // and set up focus and the Escape key once.
  const closeRef = useRef(onClose);
  closeRef.current = onClose;
  useEffect(() => {
    // Only focus the search on wide screens; on a phone it would pop the keyboard over the codex.
    if (window.matchMedia?.("(min-width: 601px)").matches) searchRef.current?.focus({ preventScroll: true });
    const onKey = (event) => { if (event.key === "Escape") closeRef.current(); };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  const words = query.trim().toLowerCase().split(/\s+/).filter(Boolean);
  // A search looks through every group, so nothing is hidden behind the wrong tab.
  const shown = entries.filter((e) => (words.length ? words.every((w) => e.search.toLowerCase().includes(w)) : group === "all" || e.group === group));
  const label = Object.fromEntries(GROUPS);

  return <div className="codex-scrim" onMouseDown={(event) => { if (event.target === event.currentTarget) onClose(); }}>
    <section className="codex-panel" role="dialog" aria-modal="true" aria-labelledby="codex-title">
      <header className="codex-head">
        <div><span className="eyebrow">RUNE DUEL</span><h2 id="codex-title">Codex</h2></div>
        <button className="modal-close" type="button" onClick={onClose} aria-label="Close the codex">✕</button>
      </header>
      <div className="codex-tools">
        <input ref={searchRef} type="search" className="codex-search" placeholder="Search runes, forms, rules…" value={query} onChange={(e) => setQuery(e.target.value)} aria-label="Search the codex" />
        <nav className="codex-tabs" aria-label="Codex sections">
          {GROUPS.map(([key, name]) => <button type="button" key={key} className={!words.length && group === key ? "is-active" : ""} aria-pressed={!words.length && group === key} onClick={() => { setGroup(key); setQuery(""); }}>{name}</button>)}
        </nav>
      </div>
      <div className="codex-body">
        {!content && <p className="codex-empty">Loading the codex from the server…</p>}
        {content && shown.length === 0 && <p className="codex-empty">Nothing matches “{query}”.</p>}
        <div className="codex-list">
          {shown.map((e) => <article key={e.id} className={`codex-entry entry-${e.group}${e.wide ? " is-wide" : ""}`}>
            <header><h3>{e.title}</h3>{(e.sub || group === "all" || words.length > 0) && <span className="codex-sub">{e.sub || label[e.group]}</span>}</header>
            {e.body}
          </article>)}
        </div>
      </div>
    </section>
  </div>;
}
