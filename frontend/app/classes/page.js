import Link from "next/link";
import { SitePage, PlayCta } from "../_site/SitePage";
import { getClasses, slug } from "../_site/data";

export const revalidate = 3600;
export const metadata = {
  title: "The four mage classes",
  description: "Flamecaller, Frostwarden, Fateweaver and Gravebound: the four mage classes of Rune Duel, how each one plays and the six runes each one rolls.",
  alternates: { canonical: "/classes" }
};

export default async function Classes() {
  const classes = await getClasses();
  return <SitePage crumbs={[[null, "Classes"]]}>
    <span className="site-eyebrow">Choose your magic</span>
    <h1>The four classes</h1>
    <p className="lead">Every mage in Rune Duel follows one of four classes. Each has its own six runes, its own rule, and its own way to win.</p>
    <div className="site-grid">
      {classes.map((c) => <Link key={c.name} href={`/classes/${slug(c.name)}`} className="site-card">
        <span className="site-tag">{c.playstyle}</span>
        <h3 style={{ marginTop: 8 }}>{c.name}</h3>
        <p>{c.coreRule}</p>
        <p aria-label="Runes">{c.runeDetails.map((r) => r.symbol).join(" ")} · {c.runeDetails.map((r) => r.name).join(", ")}</p>
      </Link>)}
    </div>
    <PlayCta />
  </SitePage>;
}
