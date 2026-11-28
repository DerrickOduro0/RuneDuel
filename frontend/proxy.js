import { NextResponse } from "next/server";

// Marks every /api call that goes through this site, so the game server knows the first X-Forwarded-For entry was set by
// Vercel (which replaces whatever a browser sends) and can trust it for the login and sign-up limits. Calls made to the
// game server directly do not carry the secret, so their X-Forwarded-For is ignored there.
// PROXY_SECRET here must match Network__ProxySecret on the game server.
export function proxy(request) {
  const headers = new Headers(request.headers);
  // Never pass on a value the browser sent.
  headers.delete("x-rune-proxy");
  const secret = process.env.PROXY_SECRET;
  if (secret) headers.set("x-rune-proxy", secret);
  return NextResponse.next({ request: { headers } });
}

export const config = {
  matcher: "/api/v1/:path*"
};
