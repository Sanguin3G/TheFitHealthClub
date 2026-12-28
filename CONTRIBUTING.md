# Contributing

**English** · [Tiếng Việt](CONTRIBUTING.vi.md)

## Branches

```
main      ← live site (thefit.com.vn). Merges from develop only.
develop   ← staging. All work lands here first.
feat/…  fix/…  chore/…  docs/…   ← short-lived, branched from develop
hotfix/…  ← urgent live fix, from main, merged into main and develop
```

- Never commit to `main` or `develop` directly; open a pull request.
- Work branches: squash merge into `develop`.
- Release: merge `develop` → `main`, tag `v0.x.y`.
- Staging and production have separate databases, so nothing on `develop` can touch live data.

## Commits

[Conventional Commits](https://www.conventionalcommits.org/): `type(scope): summary`

- Types: `feat` `fix` `chore` `docs` `refactor` `test` `perf` `ci`
- Scopes: `api` `web` `admin` `infra` `seed`
- Example: `feat(web): add Pilates timetable`

No AI co-author trailers.
