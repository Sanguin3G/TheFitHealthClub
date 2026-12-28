# Quy ước đóng góp

[English](CONTRIBUTING.md) · **Tiếng Việt**

## Nhánh

```
main      ← bản chạy thật (thefit.com.vn). Chỉ nhận merge từ develop.
develop   ← staging. Mọi thay đổi vào đây trước.
feat/…  fix/…  chore/…  docs/…   ← nhánh ngắn hạn, tách từ develop
hotfix/…  ← sửa gấp bản thật, tách từ main, merge vào cả main và develop
```

- Không commit thẳng vào `main` hay `develop`; luôn mở pull request.
- Nhánh làm việc: squash merge vào `develop`.
- Phát hành: merge `develop` → `main`, gắn tag `v0.x.y`.
- Staging và production dùng database riêng, nên `develop` không thể đụng tới dữ liệu thật.

## Commit

[Conventional Commits](https://www.conventionalcommits.org/): `type(scope): mô tả ngắn`

- Loại: `feat` `fix` `chore` `docs` `refactor` `test` `perf` `ci`
- Phạm vi: `api` `web` `admin` `infra` `seed`
- Ví dụ: `feat(web): add Pilates timetable`

Không thêm dòng đồng tác giả AI.
