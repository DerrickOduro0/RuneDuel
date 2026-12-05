# Hosting Rune Duel for free

| Part | Where | Notes |
|---|---|---|
| Database | Supabase (PostgreSQL) | Free plan pauses after a week with no activity; data is kept. |
| Game server (API) | Render, free web service | Sleeps after 15 minutes with no players; the first visit waits about a minute. |
| Game pages (front end) | Vercel, Hobby plan | Always on. Sends `/api/v1/...` calls on to Render. |

Locally nothing changes: with no PostgreSQL connection set, the API uses SQLite (`runereign.db`) as before.

## 1. Push the code to GitHub

From the `RuneReign` folder:

```
git add -A
git commit -m "Host on Render + Supabase"
git push
```

## 2. Game server on Render

1. In Render: **New > Blueprint**, connect GitHub and pick this repository. Render reads `render.yaml`.
2. It asks for one value, **ConnectionStrings__Postgres**. Use this form, with your real database password:

   ```
   Host=<supabase pooler host>;Port=5432;Database=postgres;Username=<supabase user>;Password=<your password>
   ```

   The host and user are on Supabase under **Connect > Session pooler**. The `postgresql://...` link also works, but only if the password has no `@ : / # ?` characters, so the form above is safer.
3. Click **Apply**. The first build takes several minutes.
4. When it shows **Live**, open `https://<your-service>.onrender.com/api/v1/health`. It should show `{"status":"ok"}`.
   On first start the server creates all the tables in Supabase and fills in the game content by itself.
5. Copy the service address (for example `https://rune-duel-api.onrender.com`).

Render also creates **Jwt__Key**, the secret that signs logins. Never change it, or everyone is logged out. If you move hosts later, copy it across.

## 3. Game pages on Vercel

1. **Add New > Project**, import the repository.
2. **Root Directory:** `frontend`. Preset: Next.js. Leave the build settings as they are.
3. **Environment variable:** `API_URL` = the Render address, with no `/` at the end.
4. **Deploy.** If you change `API_URL` later, redeploy, because it is read during the build.

## 4. Make yourself admin

`render.yaml` lists the admin usernames in **Admin__Users** (`WhiteMisty,Wizzpa,Diero`). The hosted database starts empty, so register one of those names on the live site **right after the first deploy**: it becomes admin straight away. Then open `/admin`.
To change the list, edit **Admin__Users** in Render (Environment tab). You can also make or remove admins from the admin page's Players tab.

## 5. Push notifications (optional)

The game can notify players when it is their turn, a match is found, a friend challenges them, or the turn timer is about to forfeit them. It needs a VAPID key pair: a public key the browser uses to subscribe, and a private key the server signs messages with. Without the keys, everything else works and the Notifications button in Settings says notifications are not set up.

1. Make a key pair once, on your own computer (needs Node.js):

   ```
   npx web-push generate-vapid-keys
   ```

   It prints a **Public Key** and a **Private Key**.
2. In Render, on the service's **Environment** tab, set:
   - `WebPush__PublicKey` = the public key
   - `WebPush__PrivateKey` = the private key
   - `WebPush__Subject` = `mailto:` and an address push services can contact about problems (for example `mailto:you@example.com`), or the game's https address
3. Save. Render restarts the server.

Keep the private key secret: never put it in the repository. Keep both keys the same afterwards: new keys make every device's subscription stop working, and players have to turn notifications on again.

To try notifications locally, set the same three values as environment variables before starting the API (PowerShell: `$env:WebPush__PublicKey="..."`, and the same for `WebPush__PrivateKey` and `WebPush__Subject`), and run the front end with `npm run build && npm start`: the service worker is left out of `next dev`. Browsers allow notifications on `http://localhost`. On iPhone and iPad, notifications only work after the game is added to the Home Screen.

## 6. Proxy secret (protects the login limits)

Logins and sign-ups are rate-limited per player address. Calls that come through the game's pages on Vercel carry the real address, but anyone can also call the Render server directly and claim any address they like. A shared secret lets the server tell the two apart.

1. Make a long random value once, for example in PowerShell:

   ```
   [Convert]::ToBase64String((1..32 | ForEach-Object { Get-Random -Maximum 256 }))
   ```

2. In Render, on the service's **Environment** tab, set `Network__ProxySecret` to it.
3. In Vercel, under **Settings > Environment Variables**, set `PROXY_SECRET` to the same value, then redeploy.
4. Check it: sign in to the live game as an admin, open the browser's developer console on that tab and run

   ```
   fetch("/api/v1/admin/request-info", { headers: { Authorization: "Bearer " + localStorage.runeToken } }).then(r => r.json()).then(console.log)
   ```

   `proxySecretSet` and `cameThroughProxy` should both be `true`, and `rateLimitAddress` should be your own address.

Until both are set the server keeps working as before and logs a warning at start-up. If the secret is set on Render but not on Vercel, every player counts as one address and sign-ups will hit the limit, so set Vercel first or both together.

## 7. Password reset emails

"Forgot your password?" emails a one-hour reset link. Render's free plan blocks normal email (SMTP), so the game sends through **Brevo**'s web API instead. Brevo is free for 300 emails a day and needs no domain of your own.

1. Make a free account at brevo.com.
2. **Senders, Domains & Dedicated IPs > Senders > Add a sender**: add the address emails should come from (for example a Gmail address made for the game) and confirm the email Brevo sends to it.
3. **SMTP & API > API Keys > Generate a new API key**. Copy it.
4. In Render, on the service's **Environment** tab, set:
   - `Email__BrevoApiKey` = the key
   - `Email__From` = the sender address from step 2
   - `App__PublicUrl` = the game's address on Vercel, with no `/` at the end (for example `https://runeduel.vercel.app`). Reset links point here.
5. Save, then try it: on the live game, log out, click **Forgot your password?** and enter your own username.

Without these, the form still answers normally but no email is sent (the server logs a warning). An admin can always set a player's password from the admin page's Players tab.

## 8. Privacy policy and Terms

The game has `/privacy` and `/terms` pages, linked from sign-up and from each player's profile. Before launch:

1. In Vercel, under **Settings > Environment Variables**, set:
   - `NEXT_PUBLIC_CONTACT_EMAIL` = an address players can write to about their data and account
   - `NEXT_PUBLIC_OPERATOR_NAME` = who runs the game (your name, or a team or studio name)
2. Redeploy. Read both pages once on the live site.

The pages are a plain-language starting point, not legal advice. If the game grows or starts taking payments, have them checked.

Google Play asks for a link where players can delete their account: use `https://<your game>/privacy` (it explains how), and the **Delete account** button in each player's profile does it.

## 9. Sign in with Google

The login screen shows a **Sign in with Google** button once the game server knows your Google client id. Without it, the button is simply hidden.

1. Open console.cloud.google.com and create a project (any name, for example "Rune Duel").
2. **APIs & Services > OAuth consent screen** (also called **Google Auth Platform > Branding**):
   - User type **External**.
   - App name "Rune Duel", your support email, and your game's address as the home page.
   - Privacy policy link: `https://<your game>/privacy`. Terms link: `https://<your game>/terms`.
   - Scopes: leave the defaults (email, profile, openid). These need no review from Google.
   - Under **Audience**, click **Publish app** so anyone can sign in, not only test users.
3. **APIs & Services > Credentials > Create credentials > OAuth client ID**:
   - Application type **Web application**.
   - **Authorized JavaScript origins**: your game's address (for example `https://runeduel.vercel.app`), plus `http://localhost` and `http://localhost:3000` for testing on your computer. No redirect URI is needed.
   - Create, then copy the **Client ID** (it ends in `.apps.googleusercontent.com`).
4. In Render, on the service's **Environment** tab, set `Google__ClientId` to it. Save.
5. On the live game, log out and try the button.

How accounts work with Google:
- A new player signs in with Google, then picks a username. Their account has no password; they can set one later in their profile.
- If a player who already has a password account signs in with Google using the same email, the two are joined: both ways work from then on.
- If you move the game to a new address (a domain of your own, say), add it to the **Authorized JavaScript origins** too.

## Moderation

- Names and mottos are checked against a built-in list of swear words and slurs. Add more words in the admin page, **Game settings > BlockedWords** (comma separated).
- Players can report each other from a profile. Reports appear in the admin page's **Reports** tab. Open a player from there to ban them, clear their motto or remove their picture.

## Everyday use

- **Updates:** push to GitHub. Render and Vercel both rebuild by themselves.
- **Database changes:** after changing the models, add a migration (`dotnet ef migrations add <Name>` in `src/RuneReign.Api`). The server applies new migrations when it starts.
- **Item pictures** uploaded on the admin page are stored in the database (1 MB each), so redeploys never lose them.

## Backups

`.github/workflows/backup.yml` copies the database every night at 03:17 UTC and keeps each copy for 30 days.

**Set it up once:** on GitHub, open the repository's **Settings > Secrets and variables > Actions > New repository secret**:
- Name: `SUPABASE_DB_URL`
- Value: `postgresql://<supabase user>:<password>@<supabase pooler host>:5432/postgres`

Then open the **Actions** tab, pick **Nightly database backup** and click **Run workflow** to check that it works. Each run leaves a file under **Artifacts**.
When you change the database password, update this secret too.

**To restore a copy:** download the artifact, unzip it, then:

```
pg_restore --clean --if-exists --no-owner --no-privileges --schema=public -d "postgresql://...your database..." runeduel-YYYY-MM-DD.dump
```

This replaces everything in the database with the copy, so stop the Render service first (Settings > Suspend) and resume it after.

## Showing up in Google

The game has public pages that search engines can read: `/how-to-play`, `/classes`, one page per class, `/runes` and one page per rune (for example `/runes/dagaz`). They are built from the game's own content and refresh every hour. There is also a `/sitemap.xml` and a `/robots.txt`.

1. In Vercel, set **NEXT_PUBLIC_SITE_URL** to the game's real address, for example `https://runeduel.com` (no slash at the end). Without it the pages use the Vercel address.
2. Go to [Google Search Console](https://search.google.com/search-console), add the site as a **URL prefix** property, and choose the **HTML tag** check. Copy only the code inside `content="..."`.
3. Set **NEXT_PUBLIC_GOOGLE_SITE_VERIFICATION** to that code in Vercel, redeploy, then press **Verify**.
4. In Search Console, open **Sitemaps** and submit `sitemap.xml`. Use **URL inspection**, then **Request indexing**, for `/` and `/runes/dagaz` to speed things up.

Google usually lists new pages within a few days to a few weeks. "Rune Duel" should come first once indexed. A plain search for "Dagaz" competes with Wikipedia and rune sites, but "Dagaz rune duel" or "Dagaz rune spells" should find the game. Your own domain and links from other sites (Reddit, itch.io, Discord servers) help most.

## Moving to a paid server later (no data lost)

1. Put the game in maintenance for a few minutes.
2. Copy the database: `pg_dump` from Supabase, then `pg_restore` (or `psql`) into the new PostgreSQL.
3. Start the API there with the same **Jwt__Key** and the new connection.
4. Point `API_URL` (or your domain) at the new server.

Everything, including item pictures, lives in the database, so it all comes across.
