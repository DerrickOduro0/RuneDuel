import Link from "next/link";
import { SitePage, PlayCta } from "../_site/SitePage";
import { getClasses, slug } from "../_site/data";

export const revalidate = 3600;
export const metadata = {
  title: "All 24 runes: meanings and spells",
  description: "Every rune in Rune Duel, from Fehu to Dagaz: its symbol, its old meaning, what it does in a duel and the eight spells it makes. Elder Futhark runes for four mage classes.",
  alternates: { canonical: "/runes" }
};

export default async function Runes() {
  const classes = await getClasses();
  return <SitePage crumbs={[[null, "Runes"]]}>
    <span className="site-eyebrow">The Elder Futhark in Rune Duel</span>
    <h1>The 24 runes</h1>
    <p className="lead">Each of the four classes rolls six runes from the Elder Futhark. A rune sets the spell&apos;s numbers and effect; the form die decides how it is cast. Pick a rune to see its meaning and its eight spells.</p>
    {classes.map((c) => <section key={c.name}>
      <h2><Link href={`/classes/${slug(c.name)}`}>{c.name}</Link> runes <span className="site-tag">{c.playstyle}</span></h2>
      <div className="site-grid">
        {c.runeDetails.map((r) => <Link key={r.name} href={`/runes/${slug(r.name)}`} className="site-card site-rune">
          <span className="site-glyph" aria-hidden="true">{r.symbol}</span>
          <span><h3>{r.name}</h3><p>{r.meaning} · {r.effect}</p></span>
        </Link>)}
      </div>
    </section>)}
    <PlayCta />
  </SitePage>;
}
