# The Fit Gym & Pilates

**English** · [Tiếng Việt](README.vi.md)

Website for a private gym and Pilates studio at Shop House K8, Green Bay Premium, Bãi Cháy, Hạ Long.
The owner edits all content (prices, timetable, coaches, reviews, hours) from an admin page.

## Stack

| Part | Tech |
|---|---|
| `web/` | Nuxt 4 (Vue), server-rendered; site in VI / EN / 中文, `/admin` |
| `api/` | ASP.NET Core 10 minimal API, EF Core, PostgreSQL |
| `seed/` | Starting content and photos from his Facebook / Google Maps, loaded into an empty database |
| Photos | Stored by the API under `Media:Root` (Railway: a volume at `/data/media`), served at `/media/…` |
| Hosting | Railway (Singapore) behind Cloudflare, domain `.vn` |

The API is never public: only the Nuxt server talks to it, over Railway's private network.

## Run locally

Needs .NET 10 SDK, Node 24+, Docker (here: inside WSL Debian).

```bash
# 1. Postgres (5433) + Mailpit (http://localhost:8026), from WSL Debian
docker compose up -d

# 2. API → http://localhost:5080
dotnet run --project api/TheFit.Api

# 3. Site → http://localhost:3100
cd web && npm install && npm run dev
```

WSL stops Debian (and the containers) when nothing is attached: keep a terminal open with `wsl -d Debian`.
The first API start creates the database and loads `seed/content.json`; to reload the seed, drop the database (`dotnet ef database drop -f` in `api/TheFit.Api`) and restart the API.
Run the production images instead: `docker compose --profile full up -d --build` → http://localhost:3101.

## Admin

http://localhost:3100/admin. There is no sign-up: the owner account is created on first start from configuration.

- Local: stored in .NET user-secrets (outside the repo). See it with `dotnet user-secrets list --project api/TheFit.Api`.
- Production: set `Admin__Email`, `Admin__Password` (and `Media__Root=/data/media` on a volume) on the API service.
- Sign-in locks for 15 minutes after 5 wrong passwords; 2-step verification can be turned on under *Tài khoản*.

## Tests

```bash
dotnet test          # needs the compose Postgres running
cd web && npm run typecheck
```

## Branches and deploys

`main` = live site · `develop` = staging · work on `feat/…`, `fix/…`, `chore/…` off `develop`.
Details: [CONTRIBUTING.md](CONTRIBUTING.md).
