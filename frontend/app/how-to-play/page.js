import Link from "next/link";
import { SitePage, PlayCta, JsonLd } from "../_site/SitePage";
import { SITE_URL, getContent, slug } from "../_site/data";

export const revalidate = 3600;
export const metadata = {
  title: "How to play: rules, runes and leagues",
  description: "Learn Rune Duel in five minutes: rune and form dice, the Break, Flow and Bind triangle, rune effects like Burn and Chill, and the ten leagues you climb each season.",
  alternates: { canonical: "/how-to-play" }
};

export default async function HowToPlay() {
  const content = await getContent();
  const { codex, states = [], forms = [], leagues = [], classes = [] } = content;
  const steps = [
    ["Pick a class", "Choose one of four mage classes. Each rolls its own six runes and has its own rule."],
    ["Roll your dice", "Each turn you roll a rune die and a form die. Together they make a spell, such as Kenaz + Bolt, a Fireball."],
    ["Choose a state", "Both mages secretly pick Break, Flow or Bind. Break beats Flow, Flow beats Bind, Bind beats Break. The winner of the clash hits harder."],
    ["Win the duel", "Bring your rival's health to zero. Ranked wins earn league points; climb from Apprentice to Archmage."]
  ];
  return <SitePage crumbs={[[null, "How to play"]]}>
    <JsonLd data={{ "@context": "https://schema.org", "@type": "HowTo", name: "How to play Rune Duel", url: `${SITE_URL}/how-to-play`, step: steps.map(([name, text]) => ({ "@type": "HowToStep", name, text })) }} />
    <span className="site-eyebrow">Learn the game</span>
    <h1>How to play Rune Duel</h1>
    <p className="lead">Rune Duel is a free 1v1 mage duel. Two players roll rune dice, outguess each other, and trade spells until one falls.</p>
    <ol>{steps.map(([name, text]) => <li key={name}><b>{name}.</b> {text}</li>)}</ol>

    <h2>Break, Flow and Bind</h2>
    <table><thead><tr><th>State</th><th>Beats</th><th>Loses to</th></tr></thead>
      <tbody>{states.map((s) => <tr key={s.name}><td className={`site-state-${s.name.toLowerCase()}`}><b>{s.name}</b></td><td>{s.beats}</td><td>{s.losesTo}</td></tr>)}</tbody></table>

    {(codex?.sections || []).map((s) => <section key={s.key}><h2>{s.title}</h2><p>{s.text}</p></section>)}

    <h2>The eight forms</h2>
    <table><thead><tr><th>Form</th><th>State</th><th>Effect</th></tr></thead>
      <tbody>{forms.map((f) => <tr key={f.name}><td><b>{f.name}</b></td><td className={`site-state-${String(f.state).toLowerCase()}`}>{f.state}</td><td>{f.blurb}</td></tr>)}</tbody></table>

    {codex?.effects?.length > 0 && <><h2>Rune effects</h2>
      <table><tbody>{codex.effects.map((e) => <tr key={e.key}><td><b>{e.name}</b></td><td>{e.text}</td></tr>)}</tbody></table></>}

    <h2>Classes</h2>
    <p>{classes.map((c, i) => <span key={c.name}>{i > 0 && ", "}<Link href={`/classes/${slug(c.name)}`}>{c.name}</Link></span>)}. See <Link href="/runes">all 24 runes</Link>, from <Link href="/runes/fehu">Fehu</Link> to <Link href="/runes/dagaz">Dagaz</Link>.</p>

    <h2>Leagues and the Hall of Fame</h2>
    <p>Ranked duels move you up ten leagues: {leagues.slice().sort((a, b) => b.number - a.number).map((l) => l.name).join(", ")}. {content.rules?.wheelSummary} The top mage each month with at least {content.rules?.minimumChampionMatches ?? 30} ranked duels is crowned and joins the Hall of Fame.</p>
    <PlayCta />
  </SitePage>;
}
