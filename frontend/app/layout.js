import "./fonts.css";
import "./globals.css";
import "./parchment.css";
import "./refine.css";
import "./mobile.css";
import "./hud.css";
import "./duel.css";
import "./feel.css";
import "./arena.css";
import { SITE_URL, SITE_DESCRIPTION } from "./_site/data";

const share = { url: "/scenes/home.jpg", width: 1880, height: 984, alt: "Rune Duel: two mages duel with runes" };

export const metadata = {
  metadataBase: new URL(SITE_URL),
  title: { default: "Rune Duel: free online rune mage duel game", template: "%s · Rune Duel" },
  description: SITE_DESCRIPTION,
  applicationName: "Rune Duel",
  keywords: ["Rune Duel", "rune game", "runes", "Elder Futhark", "Dagaz", "Kenaz", "Isa", "Fehu", "mage duel", "1v1 duel game", "dice game", "online card battle", "free browser game"],
  alternates: { canonical: "/" },
  openGraph: { type: "website", siteName: "Rune Duel", title: "Rune Duel", description: SITE_DESCRIPTION, url: "/", images: [share] },
  twitter: { card: "summary_large_image", title: "Rune Duel", description: SITE_DESCRIPTION, images: [share.url] },
  // Set NEXT_PUBLIC_GOOGLE_SITE_VERIFICATION to the code Google Search Console gives you.
  verification: process.env.NEXT_PUBLIC_GOOGLE_SITE_VERIFICATION ? { google: process.env.NEXT_PUBLIC_GOOGLE_SITE_VERIFICATION } : undefined,
  icons: { icon: [{ url: "/icons/icon.svg", type: "image/svg+xml" }, { url: "/icons/icon-192.png", sizes: "192x192" }], apple: "/icons/apple-touch-icon.png" },
  // iPhones only allow push notifications for games added to the Home Screen; this makes that copy open full screen.
  appleWebApp: { capable: true, title: "Rune Duel", statusBarStyle: "black" }
};

// Tells search engines what the site is, so "Rune Duel" can show as a game with its own name.
const siteData = [
  { "@context": "https://schema.org", "@type": "WebSite", name: "Rune Duel", url: SITE_URL },
  { "@context": "https://schema.org", "@type": "VideoGame", name: "Rune Duel", url: SITE_URL, description: SITE_DESCRIPTION, genre: ["Strategy", "Dice", "Duel"], gamePlatform: ["Web browser", "Android", "iOS"], applicationCategory: "Game", playMode: "MultiPlayer", numberOfPlayers: { "@type": "QuantitativeValue", value: 2 }, offers: { "@type": "Offer", price: 0, priceCurrency: "USD" }, image: `${SITE_URL}/scenes/home.jpg` }
];

export const viewport = { width: "device-width", initialScale: 1, themeColor: "#0b0e13" };

export default function RootLayout({ children }) {
  return (
    <html lang="en">
      <body>
        <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: JSON.stringify(siteData).replace(/</g, "\u003c") }} />
        {children}
      </body>
    </html>
  );
}
