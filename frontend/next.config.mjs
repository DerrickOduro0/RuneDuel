// API calls go to the game server. Locally that is the API on port 5187;
// on Vercel, set API_URL to the Render address (for example https://rune-duel-api.onrender.com).
const apiUrl = (process.env.API_URL || "http://127.0.0.1:5187").replace(/\/+$/, "");

// The live connection (SignalR) goes straight to the game server, because the rewrite below cannot carry a WebSocket.
// HUB_URL overrides it when the browser must use a different address from API_URL.
const hubUrl = process.env.HUB_URL || `${apiUrl}/hubs/game`;

const nextConfig = {
  env: {
    NEXT_PUBLIC_HUB_URL: hubUrl
  },
  async rewrites() {
    return [
      {
        source: "/api/v1/:path*",
        destination: `${apiUrl}/api/v1/:path*`
      }
    ];
  }
};

export default nextConfig;
