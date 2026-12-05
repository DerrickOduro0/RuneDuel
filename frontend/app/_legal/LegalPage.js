import Link from "next/link";
import { CONTACT_EMAIL, UPDATED } from "./details";
import "./legal.css";

export function Contact() {
  return CONTACT_EMAIL
    ? <a href={`mailto:${CONTACT_EMAIL}`}>{CONTACT_EMAIL}</a>
    : <span>the contact address on this page (coming soon)</span>;
}

export function LegalPage({ title, children }) {
  return <main className="legal">
    <nav className="legal-top"><Link href="/">← Back to the game</Link><span><Link href="/privacy">Privacy</Link> · <Link href="/terms">Terms</Link></span></nav>
    <article>
      <span className="legal-eyebrow">Rune Duel</span>
      <h1>{title}</h1>
      <p className="legal-updated">Last updated {UPDATED}</p>
      {children}
    </article>
  </main>;
}
