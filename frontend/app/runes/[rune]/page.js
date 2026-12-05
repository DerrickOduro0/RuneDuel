import Link from "next/link";
import { notFound } from "next/navigation";
import { SitePage, PlayCta, JsonLd } from "../../_site/SitePage";
import { SITE_URL, getContent, getRunes, slug } from "../../_site/data";

export const revalidate = 3600;

export async function generateStaticParams() {
  return (await getRunes()).map((r) => ({ rune: slug(r.name) }));
}

async function find(params) {
  const { rune } = await params;
  return (await getRunes()).find((r) => slug(r.name) === rune);
}

export async function generateMetadata({ params }) {
  const r = await find(params);
  if (!r) return {};
  const description = `${r.name} (${r.symbol}) is the rune of ${r.meaning}. In Rune Duel it is a ${r.className} rune: ${r.effect}. See its eight spells, like ${r.spells.slice(0, 2).map((s) => s.name).join(" and ")}.`;
  return {
    title: `${r.name} rune (${r.symbol}): meaning and spells`,
    description,
    alternates: { canonical: `/runes/${slug(r.name)}` },
    openGraph: { title: `${r.name} rune · Rune Duel`, description }
  };
}

const stateClass = (s) => `site-state-${String(s).toLowerCase()}`;

export default async function RunePage({ params }) {
  const r = await find(params);
  if (!r) notFound();
  const content = await getContent();
  const forms = Object.fromEntries((content.forms || []).map((f) => [f.name, f]));
  const siblings = content.codex.runes.filter((x) => x.className === r.className && x.name !== r.name);
  return <SitePage crumbs={[["/runes", "Runes"], [null, r.name]]}>
    <JsonLd data={{ "@context": "https://schema.org", "@type": "DefinedTerm", name: `${r.name} (${r.symbol})`, description: `The ${r.name} rune means ${r.meaning}. In Rune Duel: ${r.effect}.`, url: `${SITE_URL}/runes/${slug(r.name)}`, inDefinedTermSet: { "@type": "DefinedTermSet", name: "Rune Duel runes", url: `${SITE_URL}/runes` } }} />
    <div className="site-hero">
      <span className="site-glyph big" aria-hidden="true">{r.symbol}</span>
      <div>
        <span className="site-eyebrow">{r.className} rune</span>
        <h1>{r.name}</h1>
        <p className="lead">The rune of <b>{r.meaning}</b>. In a duel: <b>{r.effect}</b>.</p>
      </div>
    </div>

    <h2>What {r.name} means</h2>
    <p>{r.name} ({r.symbol}) is one of the 24 runes of the Elder Futhark, the oldest runic alphabet, where it stands for {r.meaning}. In Rune Duel it belongs to the <Link href={`/classes/${slug(r.className)}`}>{r.className}</Link>, and when the rune die lands on it the spell does: {r.effect}.</p>

    <h2>The eight {r.name} spells</h2>
    <p>The rune die picks the rune; the eight-sided form die picks how it is cast. Each pairing is its own spell, and the form also sets the state it wants (Break, Flow or Bind).</p>
    <table>
      <thead><tr><th>Spell</th><th>Form</th><th>State</th><th>What the form does</th></tr></thead>
      <tbody>{r.spells.map((s) => <tr key={s.form}><td><b>{s.name}</b></td><td>{s.form}</td><td className={stateClass(s.state)}>{s.state}</td><td>{forms[s.form]?.blurb || ""}</td></tr>)}</tbody>
    </table>

    <h2>Other {r.className} runes</h2>
    <div className="site-grid">
      {siblings.map((x) => <Link key={x.name} href={`/runes/${slug(x.name)}`} className="site-card site-rune">
        <span className="site-glyph" aria-hidden="true">{x.symbol}</span>
        <span><h3>{x.name}</h3><p>{x.meaning}</p></span>
      </Link>)}
    </div>
    <PlayCta text={`Cast ${r.name} in Rune Duel`} />
  </SitePage>;
}
