// The web app manifest: lets players install Rune Duel to their home screen or desktop.
// Colours come from the refine.css tokens (--r-bg for the background and browser bar).
export default function manifest() {
  return {
    name: "Rune Duel",
    short_name: "Rune Duel",
    description: "A free 1v1 rune mage duel. Roll rune dice, outguess your rival and climb ten leagues.",
    id: "/",
    start_url: "/",
    scope: "/",
    display: "standalone",
    orientation: "any",
    background_color: "#0b0e13",
    theme_color: "#0b0e13",
    categories: ["games"],
    icons: [
      { src: "/icons/icon-192.png", sizes: "192x192", type: "image/png", purpose: "any" },
      { src: "/icons/icon-512.png", sizes: "512x512", type: "image/png", purpose: "any" },
      { src: "/icons/maskable-192.png", sizes: "192x192", type: "image/png", purpose: "maskable" },
      { src: "/icons/maskable-512.png", sizes: "512x512", type: "image/png", purpose: "maskable" },
      { src: "/icons/icon.svg", sizes: "any", type: "image/svg+xml", purpose: "any" }
    ]
  };
}
