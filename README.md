# Rune Duel

An online 1v1 mage duel game. Players pick one of four classes, duel with runes, dice and the Break/Flow/Bind triangle, climb ten leagues, and are crowned at the monthly Wheel.

- **API:** ASP.NET Core minimal APIs in `src/RuneReign.Api` (REST + JWT, so a future Unity client can use it unchanged).
- **Rules:** plain C# in `src/RuneReign.Domain` (combat engine, league rules, the Shade bot, talismans). No web or database code.
- **Front end:** Next.js in `frontend`.
- **Database:** PostgreSQL when hosted (EF Core migrations), SQLite locally.

The original design brief is in [docs/original-brief.md](docs/original-brief.md), and the first combat prototype is [docs/combat-prototype.html](docs/combat-prototype.html). Hosting steps are in [DEPLOY.md](DEPLOY.md).

## Run locally

Needs the .NET 10 SDK and Node.js.

```powershell
dotnet run --project src\RuneReign.Api --urls http://127.0.0.1:5187 --environment Development
```

```powershell
cd frontend
npm install
npm run dev
```

Open http://localhost:3000. The front end sends `/api/v1/...` calls to the API on port 5187 (set `API_URL` to change it). Swagger is at http://127.0.0.1:5187/swagger in Development.

With no PostgreSQL connection the API uses a SQLite file, `runereign.db`, created next to where you start it. `GameRules.json` only seeds a new database; after that, rules and settings live in the database and are edited from the admin page (`/admin`).

Test endpoints (`/api/v1/test/...`) are off when `ASPNETCORE_ENVIRONMENT=Production`.

## Tests

```powershell
dotnet test RuneReign.sln
```

Unit tests cover the rules, leagues and talismans. API tests start the real server in memory against a throwaway SQLite database and play through it over HTTP.

## Database changes

Migrations are written for PostgreSQL:

```powershell
dotnet ef migrations add <Name> --project src\RuneReign.Api
```

Hosted databases apply them at start-up. Local SQLite databases are created from the model, and new columns must also be added to `EnsureSqliteSchema` so existing local files pick them up.
