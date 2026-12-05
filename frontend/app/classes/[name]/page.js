import Link from "next/link";
import { notFound } from "next/navigation";
import { SitePage, PlayCta } from "../../_site/SitePage";
import { getClasses, slug } from "../../_site/data";

export const revalidate = 3600;

export async function generateStaticParams() {
  return (await getClasses()).map((c) => ({ name: slug(c.name) }));
}

async function find(params) {
  const { name } = await params;
  return (await getClasses()).find((c) => slug(c.name) === name);
}

export async function generateMetadata({ params }) {
  const c = await find(params);
  if (!c) return {};
  const description = `How to play the ${c.name} in Rune Duel: ${c.playstyle.toLowerCase()}. ${c.coreRule}. Runes: ${c.runeDetails.map((r) => r.name).join(", ")}.`;
  return { title: `${c.name} class guide`, description, alternates: { canonical: `/classes/${slug(c.name)}` }, openGraph: { title: `${c.name} · Rune Duel`, description } };
}

export default async function ClassPage({ params }) {
  const c = await find(params);
  if (!c) notFound();
  return <SitePage crumbs={[["/classes", "Classes"], [null, c.name]]}>
    <span className="site-eyebrow">{c.playstyle}</span>
    <h1>{c.name}</h1>
    <p className="lead"><b>Class rule:</b> {c.coreRule}.</p>
    {c.guide && <><h2>How to play the {c.name}</h2><p>{c.guide}</p></>}
    <h2>The six {c.name} runes</h2>
    <div className="site-grid">
      {c.runeDetails.map((r) => <Link key={r.name} href={`/runes/${slug(r.name)}`} className="site-card site-rune">
        <span className="site-glyph" aria-hidden="true">{r.symbol}</span>
        <span><h3>{r.name}</h3><p>{r.meaning} · {r.effect}</p></span>
      </Link>)}
    </div>
    <PlayCta text={`Play as a ${c.name}`} />
  </SitePage>;
}
