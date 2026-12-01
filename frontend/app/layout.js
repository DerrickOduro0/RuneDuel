import "./fonts.css";
import "./globals.css";
import "./parchment.css";
import "./refine.css";
import "./mobile.css";
import "./hud.css";
import "./duel.css";

export const metadata = {
  title: "Rune Duel",
  description: "Climb the ladder. Master your class.",
  icons: { icon: [{ url: "/icons/icon.svg", type: "image/svg+xml" }, { url: "/icons/icon-192.png", sizes: "192x192" }], apple: "/icons/apple-touch-icon.png" },
  // iPhones only allow push notifications for games added to the Home Screen; this makes that copy open full screen.
  appleWebApp: { capable: true, title: "Rune Duel", statusBarStyle: "black" }
};

export const viewport = { width: "device-width", initialScale: 1, themeColor: "#0b0e13" };

export default function RootLayout({ children }) {
  return (
    <html lang="en">
      <body>{children}</body>
    </html>
  );
}
