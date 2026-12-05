import Link from "next/link";
import "./site.css";

// The frame of the public pages: a top bar with the game's sections and a big Play button, and a footer.
export function SitePage({ children, crumbs = [] }) {
  return <div className="site">
    <header className="site-top">
      <Link href="/" className="site-brand"><img src="/icons/icon.svg" alt="" width="28" height="28" /><span>Rune Duel</span></Link>
      <nav aria-label="Game guide">
        <Link href="/how-to-play">How to play</Link>
        <Link href="/classes">Classes</Link>
        <Link href="/runes">Runes</Link>
      </nav>
      <Link href="/" className="site-play">Play free</Link>
    </header>
    {crumbs.length > 0 && <nav className="site-crumbs" aria-label="You are here">
      <Link href="/">Rune Duel</Link>{crumbs.map(([href, label]) => <span key={label}> / {href ? <Link href={href}>{label}</Link> : label}</span>)}
    </nav>}
    <main className="site-main">{children}</main>
    <footer className="site-foot">
      <p><b>Rune Duel</b> is a free online 1v1 mage duel game you play in your browser or install on your phone.</p>
      <p><Link href="/how-to-play">How to play</Link> · <Link href="/classes">Classes</Link> · <Link href="/runes">Runes</Link> · <Link href="/privacy">Privacy</Link> · <Link href="/terms">Terms</Link></p>
    </footer>
  </div>;
}

export function PlayCta({ text = "Play Rune Duel free" }) {
  return <div className="site-cta"><Link href="/" className="site-play big">{text}</Link><span>No download needed. Works on phones and computers.</span></div>;
}

// Structured data so search engines know what a page is about.
export function JsonLd({ data }) {
  return <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: JSON.stringify(data).replace(/</g, "\\u003c") }} />;
}
