# The Fit Gym & Pilates

**Visit the site: [thefit.com.vn](https://thefit.com.vn)**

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
- Sign-in locks for 15 minutes after 5 wrong passwords; each user can update their display name, password, and 2-step verification under *Tài khoản*.
- *Bảo mật* (Owner & Developer) tracks the 90-day sign-in & security event log, manages additional admin accounts/roles (`Owner`, `Developer`, `Staff`), and configures anti-spam alert thresholds.
- *Bảo mật → Sao lưu dữ liệu* downloads one `.zip` with every table as JSON plus all photos (no admin passwords or sign-in keys). The Railway Hobby plan has no automatic volume backups, so the owner keeps monthly copies in their own Google Drive; the báo cáo email adds a to-do when the last copy is over 30 days old. Restoring is a developer job: import `du-lieu/*.json` and copy `anh/` to `Media__Root`.
- *Thông báo* stays clean for urgent security or technical failures only (3+ wrong passwords, lockouts, 2FA/reset events, sustained ≥ 20 rate-limit floods, forward failures and server errors, grouped per 24 hours). Routine sign-ins, enquiries, pending reviews and blocked spam stay in *Bảo mật*, *Hộp thư*, *Đánh giá* and *Báo cáo*.
- *Báo cáo & Xuất file* previews weekly/monthly stats, exports Excel (`.xlsx`) / CSV files, and schedules automated email summaries to configured owner/manager addresses when email sending is set up (below).

## Visitor forms and email

Contact, review and problem-report forms use [Cloudflare Turnstile](https://developers.cloudflare.com/turnstile/) (free), a hidden honeypot field and a per-IP limit (5 per 10 minutes). Locally they use Cloudflare's test keys and Mailpit (http://localhost:8026). The privacy policy (`/chinh-sach-bao-mat` / `/privacy`) covers data collected under Decree 13/2023/ND-CP, and social posts on `/tin-tuc` / `/updates` only load third-party embeds when clicked.

| Production setting | Service | Value |
| --- | --- | --- |
| `NUXT_PUBLIC_TURNSTILE_SITE_KEY` | web | Turnstile site key |
| `Turnstile__SecretKey` | API | Turnstile secret (without it every form is rejected) |
| `Mail__ResendApiKey`, `Mail__From` | API | [Resend](https://resend.com) (free: 3,000 emails a month, 100 a day). Used on Railway because the Hobby plan blocks SMTP. `Mail__From` must be on a domain verified in Resend, e.g. `The Fit <lienhe@thefit.com.vn>` |
| `Mail__ResendWebhookSecret` | API | Signing secret (`whsec_…`) of the Resend webhook for `email.received` → `https://www.thefit.com.vn/api/public/inbound-email`. Turns on receiving mail at `lienhe@`: each email is checked (blocked senders, SPF/DKIM/DMARC, auto-replies, daily limit) and forwarded to the list on the admin *Email* page, with Reply going to the sender. Needs Receiving enabled on the domain in Resend (its MX record) and a **Full access** API key |
| `Mail__Host`, `Mail__Port`, `Mail__User`, `Mail__Password` | API | Any SMTP server instead of Resend (Mailpit locally, or Railway Pro) |
| `Mail__To` | API | Initial owner recipient copied once into the admin *Email* page on first startup. After that, leaving the admin list empty means nobody receives it |
| `Mail__DevTo` | API | Initial developer recipient copied once into the admin *Email* page on first startup (empty admin list = nobody). Default rules on the *Email* page keep alerts quiet (daytime enquiry cap & night quiet hours, batched pending-review reminders, and developer cooldowns — all customizable under *"Tùy chỉnh thêm"*) |
| `Site__Url` | API | Optional. Website address used for the logo and the buttons in emails (e.g. `https://thefit.com.vn`). Defaults to the `Mail__From` domain; test domains (`.local`, `.test`) get no links |

Review photos are public under `/media`; problem-report screenshots are kept in `private-media` next to the media folder (same volume) and are only readable in the admin. Visitor phone numbers and emails are never public and are masked in emails and in the admin until "Hiện" is pressed.

## Tests

```bash
dotnet test          # needs the compose Postgres running
cd web && npm run typecheck
```

## Branches and deploys

`main` = live site · `develop` = staging · work on `feat/…`, `fix/…`, `chore/…` off `develop`.
Details: [CONTRIBUTING.md](CONTRIBUTING.md).

### Railway

Project `the-fit`, environment `production`, all in Singapore, deploying `main` on every merge:

| Service | Source | Notes |
| --- | --- | --- |
| `web` | `web/Dockerfile` (root `/web`) | public domain, port 3000 |
| `api` | `api/Dockerfile` | private only; volume `/data` for photos; health check `/health` |
| `Postgres` | Railway template | private only |

`web`: `NUXT_API_BASE=http://${{api.RAILWAY_PRIVATE_DOMAIN}}:8080`, `NUXT_PUBLIC_SITE_URL`, `NUXT_PUBLIC_TURNSTILE_SITE_KEY`, `NUXT_SITE_ENV` (`staging` keeps search engines out while on the `*.up.railway.app` preview; set `production` once the real domain is live).
`api`: `ConnectionStrings__Default` (built from the Postgres variables), `Media__Root=/data/media`, `Admin__*`, `Turnstile__SecretKey`, `Mail__*`. Passwords and keys live only in Railway's variables, never in the repo.

**Forgotten password**: "Quên mật khẩu?" on the sign-in page emails a link that sets a new password (once, within an hour, 3 links an hour per account; 2-step verification stays on). It goes to the account's recovery email, or to the sign-in email when there is none. An address on the site's own domain never gets a link, because that mail lands in *Hộp thư*, which staff can read: such accounts add a recovery email under *Tài khoản* first. Without `Mail__*` no link is sent. An Owner can also set a new password for others in *Bảo mật*.

**Locked out of the admin** (no working recovery email, or the 2-step verification phone and recovery codes lost): on the `api` service set `Admin__ResetPassword` to a new password (with `Admin__Email` matching the account) and redeploy. On start the API gives that account the new password, turns 2-step verification off, clears the lockout and signs every device out, and shows a notice in Thông báo. It runs once; remove the variable afterwards, then sign in, change the password and turn 2-step verification back on.

**Checks:** every pull request into `develop` or `main` runs the API tests (against a throwaway Postgres) and a type check and build of the website (`.github/workflows/checks.yml`).

### Staging

Environment `staging` in the same project deploys `develop` on every merge, so changes can be tried on a real server before they reach the live site.
Address: https://web-staging-staging-0d68f7e3.up.railway.app (admin at `/admin`).

| Service | Source | Notes |
| --- | --- | --- |
| `web-staging` | `develop`, root `/web` | public domain, port 3000 |
| `api-staging` | `develop`, `api/Dockerfile` | private only (`api-staging.railway.internal`); volume `api-staging-media` at `/data` |
| `Postgres-zDEl` | Railway template | its own database, separate from the live one |

`web-staging`: `NUXT_API_BASE=http://${{api-staging.RAILWAY_PRIVATE_DOMAIN}}:8080`, `NUXT_SITE_ENV=staging` (never indexed), Cloudflare's always-pass Turnstile test key.
`api-staging`: the matching Turnstile test secret, its own `Admin__*` sign-in and no `Mail__*`, so testing never emails real customers.

Auto-deploy needs the **Railway GitHub App installed** on the repository (GitHub → Settings → Applications → Installed GitHub Apps → Railway), not only authorized. Without it Railway can still build on request but never reacts to a merge.

## License

The source is public to read, but no license is granted: all rights reserved. The name, logo and photos belong to The Fit.
