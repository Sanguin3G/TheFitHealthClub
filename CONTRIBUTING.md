# Contributing

## Branches

| Branch | Purpose | Deploys to |
|---|---|---|
| `main` | Production. Only receives merges from `develop` (or `hotfix/*`). | Railway production (`thefit.vn`) |
| `develop` | Integration. All work branches merge here first. | Railway staging |
| `feat/<short-name>` | New feature, e.g. `feat/schedule-admin` | — |
| `fix/<short-name>` | Bug fix, e.g. `fix/zalo-link-mobile` | — |
| `chore/<short-name>` | Tooling, deps, config, e.g. `chore/bump-nuxt` | — |
| `docs/<short-name>` | Documentation only | — |
| `hotfix/<short-name>` | Urgent production fix, branched from `main`, merged into `main` **and** `develop` | — |

Rules:

- Never commit directly to `main` or `develop`; open a pull request.
- Branch names: lowercase, kebab-case, a few words at most.
- Keep branches short-lived; rebase on `develop` before opening a PR.
- Merge work branches with **squash merge**; merge `develop` → `main` with a **merge commit** so releases are visible.
- Tag releases on `main` with SemVer: `v0.1.0`, `v0.2.0`, …

## Commit messages

[Conventional Commits](https://www.conventionalcommits.org/):

```
<type>(<optional scope>): <imperative summary, ≤ 72 chars>

<optional body: what and why>
```

Types: `feat`, `fix`, `chore`, `docs`, `refactor`, `test`, `perf`, `style`, `ci`, `build`.
Scopes: `api`, `web`, `admin`, `infra`, `seed`.

Examples:

```
feat(web): add weekly Pilates timetable
fix(api): reject uploads larger than 8 MB
chore(infra): pin postgres image to 17-alpine
```

No AI attribution or `Co-Authored-By` trailers in commits or PR descriptions.
