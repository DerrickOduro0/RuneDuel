import { SITE_URL, getClasses, getRunes, slug } from "./_site/data";

export const revalidate = 3600;

// The pages search engines should know about. Submit /sitemap.xml in Google Search Console.
export default async function sitemap() {
  const [runes, classes] = await Promise.all([getRunes(), getClasses()]);
  const page = (path, priority) => ({ url: `${SITE_URL}${path}`, changeFrequency: "weekly", priority });
  return [
    page("/", 1),
    page("/how-to-play", 0.9),
    page("/runes", 0.9),
    page("/classes", 0.8),
    ...classes.map((c) => page(`/classes/${slug(c.name)}`, 0.7)),
    ...runes.map((r) => page(`/runes/${slug(r.name)}`, 0.7)),
    page("/privacy", 0.2),
    page("/terms", 0.2)
  ];
}
