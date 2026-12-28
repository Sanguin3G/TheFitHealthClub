# The Fit Gym & Pilates

**Xem trang web: [thefit.com.vn](https://thefit.com.vn)**

[English](README.md) · **Tiếng Việt**

Website cho phòng tập gym và Pilates riêng tư tại Shop House K8, Green Bay Premium, Bãi Cháy, Hạ Long.
Chủ phòng tập tự sửa mọi nội dung (bảng giá, lịch tập, HLV, đánh giá, giờ mở cửa) trong trang quản trị.

## Công nghệ

| Phần | Công nghệ |
|---|---|
| `web/` | Nuxt 4 (Vue), render phía server; giao diện VI / EN / 中文, `/admin` |
| `api/` | ASP.NET Core 10 minimal API, EF Core, PostgreSQL |
| `seed/` | Nội dung và ảnh ban đầu lấy từ Facebook / Google Maps của phòng tập, nạp vào database trống |
| Ảnh | API lưu trong `Media:Root` (Railway: volume tại `/data/media`), phục vụ qua `/media/…` |
| Hosting | Railway (Singapore) sau Cloudflare, tên miền `.vn` |

API không mở ra internet: chỉ server Nuxt gọi tới, qua mạng nội bộ của Railway.

## Chạy trên máy

Cần .NET 10 SDK, Node 24+, Docker (ở đây: trong WSL Debian).

```bash
# 1. Postgres (5433) + Mailpit (http://localhost:8026), chạy trong WSL Debian
docker compose up -d

# 2. API → http://localhost:5080
dotnet run --project api/TheFit.Api

# 3. Website → http://localhost:3100
cd web && npm install && npm run dev
```

WSL sẽ tắt Debian (và các container) khi không còn gì kết nối: giữ một terminal mở với `wsl -d Debian`.
Lần chạy API đầu tiên sẽ tạo database và nạp `seed/content.json`; muốn nạp lại seed thì xóa database (`dotnet ef database drop -f` trong `api/TheFit.Api`) rồi chạy lại API.
Chạy bản production thay thế: `docker compose --profile full up -d --build` → http://localhost:3101.

## Trang quản trị

http://localhost:3100/admin. Không có đăng ký: tài khoản chủ được tạo từ cấu hình ở lần chạy đầu.

- Trên máy: lưu trong .NET user-secrets (ngoài repo). Xem bằng `dotnet user-secrets list --project api/TheFit.Api`.
- Production: đặt `Admin__Email`, `Admin__Password` (và `Media__Root=/data/media` trên volume) cho service API.
- Sai mật khẩu 5 lần sẽ khóa 15 phút; mỗi tài khoản có thể tự đổi tên hiển thị, mật khẩu và bật xác thực 2 bước ở mục *Tài khoản*.
- Mục *Bảo mật* (Chủ phòng tập & Người phát triển) xem tổng quan an toàn, nhật ký đăng nhập 90 ngày, thêm/sửa tài khoản quản trị với phân quyền (`Owner`, `Developer`, `Staff`) và chỉnh ngưỡng cảnh báo chống spam.
- *Bảo mật → Sao lưu dữ liệu* tải một file `.zip` gồm toàn bộ dữ liệu (JSON) và mọi ảnh (không gồm mật khẩu quản trị và khóa đăng nhập). Gói Railway Hobby không có sao lưu tự động, nên chủ phòng tập cất bản sao mỗi tháng vào Google Drive riêng; email báo cáo sẽ nhắc khi bản gần nhất quá 30 ngày. Khôi phục cần người phát triển: nạp `du-lieu/*.json` và chép `anh/` vào `Media__Root`.
- Mục *Thông báo* chỉ giữ những cảnh báo thực sự khẩn cấp hoặc cần xử lý (sai mật khẩu nhiều lần, khóa tài khoản, tắt 2 bước, chặn quét tốc độ cao ≥ 20 lượt/24h, lỗi chuyển tiếp email và lỗi máy chủ, tự gộp theo 24 giờ). Đăng nhập bình thường, khách hỏi, đánh giá và tin rác được gom gọn ở *Bảo mật*, *Hộp thư*, *Đánh giá* và *Báo cáo*.
- Mục *Báo cáo & Xuất file* xem thống kê tuần/tháng, tải file Excel (`.xlsx`) / CSV và hẹn giờ gửi báo cáo định kỳ tới các email đã cấu hình khi đã cài gửi email (xem bên dưới).

## Biểu mẫu của khách và email

Biểu mẫu hỏi tư vấn, đánh giá và báo lỗi dùng [Cloudflare Turnstile](https://developers.cloudflare.com/turnstile/) (miễn phí), một ô bẫy ẩn và giới hạn theo IP (5 lần / 10 phút). Trên máy dùng khóa thử của Cloudflare và Mailpit (http://localhost:8026). Trang *Chính sách bảo mật* (`/chinh-sach-bao-mat`) giải thích dữ liệu thu thập theo Nghị định 13/2023/NĐ-CP, và bài đăng mạng xã hội ở `/tin-tuc` chỉ tải trình phát bên thứ ba khi khách bấm xem.

| Cấu hình production | Service | Giá trị |
| --- | --- | --- |
| `NUXT_PUBLIC_TURNSTILE_SITE_KEY` | web | Site key của Turnstile |
| `Turnstile__SecretKey` | API | Secret của Turnstile (thiếu thì mọi biểu mẫu bị từ chối) |
| `Mail__ResendApiKey`, `Mail__From` | API | [Resend](https://resend.com) (miễn phí: 3.000 email/tháng, 100 email/ngày). Dùng trên Railway vì gói Hobby chặn SMTP. `Mail__From` phải thuộc tên miền đã xác minh trong Resend, ví dụ `The Fit <lienhe@thefit.com.vn>` |
| `Mail__ResendWebhookSecret` | API | Mã ký (`whsec_…`) của webhook Resend cho sự kiện `email.received` → `https://www.thefit.com.vn/api/public/inbound-email`. Bật việc nhận email gửi tới `lienhe@`: mỗi email được kiểm tra (người gửi bị chặn, SPF/DKIM/DMARC, thư tự động, giới hạn mỗi ngày) rồi chuyển tiếp tới danh sách ở trang *Email* trong quản trị; bấm Trả lời là trả lời thẳng cho người gửi. Cần bật Receiving cho tên miền trong Resend (bản ghi MX của nó) và API key loại **Full access** |
| `Mail__Host`, `Mail__Port`, `Mail__User`, `Mail__Password` | API | Máy chủ SMTP bất kỳ thay cho Resend (Mailpit trên máy, hoặc Railway Pro) |
| `Mail__To` | API | Email nhận gợi ý ban đầu (tự chép một lần vào trang *Email* khi khởi động lần đầu; sau đó để trống danh sách nghĩa là không gửi cho ai) |
| `Mail__DevTo` | API | Email nhận báo lỗi gợi ý ban đầu (chép một lần tương tự; để trống = không gửi cho ai). Quy tắc mặc định trên trang *Email* tự giảm làm phiền (giữ tin ban đêm, gộp nhắc đánh giá, giãn cách cảnh báo lỗi — có thể mở *"Tùy chỉnh thêm"* để chỉnh) |
| `Site__Url` | API | Không bắt buộc. Địa chỉ trang web dùng cho logo và nút bấm trong email (vd. `https://thefit.com.vn`). Mặc định lấy tên miền của `Mail__From`; tên miền thử (`.local`, `.test`) thì không có link |

Ảnh kèm đánh giá công khai dưới `/media`; ảnh chụp màn hình báo lỗi nằm ở `private-media` cạnh thư mục media (cùng volume) và chỉ xem được trong trang quản trị. Số điện thoại, email của khách không bao giờ công khai, và được che trong email và trang quản trị cho tới khi bấm "Hiện".

## Kiểm thử

```bash
dotnet test          # cần Postgres của compose đang chạy
cd web && npm run typecheck
```

## Nhánh và triển khai

`main` = bản đang chạy thật · `develop` = staging · làm việc trên `feat/…`, `fix/…`, `chore/…` tách từ `develop`.
Chi tiết: [CONTRIBUTING.vi.md](CONTRIBUTING.vi.md).

### Railway

Dự án `the-fit`, môi trường `production`, đặt tại Singapore, tự triển khai `main` mỗi lần merge:

| Service | Nguồn | Ghi chú |
| --- | --- | --- |
| `web` | `web/Dockerfile` (thư mục `/web`) | có tên miền công khai, cổng 3000 |
| `api` | `api/Dockerfile` | chỉ mạng nội bộ; volume `/data` chứa ảnh; kiểm tra `/health` |
| `Postgres` | template của Railway | chỉ mạng nội bộ |

`web`: `NUXT_API_BASE=http://${{api.RAILWAY_PRIVATE_DOMAIN}}:8080`, `NUXT_PUBLIC_SITE_URL`, `NUXT_PUBLIC_TURNSTILE_SITE_KEY`, `NUXT_SITE_ENV` (`staging` để Google không lập chỉ mục khi còn dùng địa chỉ `*.up.railway.app`; đổi sang `production` khi có tên miền thật).
`api`: `ConnectionStrings__Default` (ghép từ biến của Postgres), `Media__Root=/data/media`, `Admin__*`, `Turnstile__SecretKey`, `Mail__*`. Mật khẩu và khóa chỉ nằm trong biến của Railway, không bao giờ nằm trong repo.

**Không vào được trang quản trị** (quên mật khẩu, mất cả điện thoại Xác minh 2 bước lẫn mã khôi phục): trên service `api` đặt `Admin__ResetPassword` là mật khẩu mới (`Admin__Email` đúng tài khoản) rồi deploy lại. Khi khởi động, API đặt mật khẩu mới cho tài khoản đó, tắt Xác minh 2 bước, gỡ khóa đăng nhập, đăng xuất mọi thiết bị và báo trong mục Thông báo. Việc này chỉ chạy một lần; sau đó xóa biến, đăng nhập, đổi mật khẩu và bật lại Xác minh 2 bước.

**Kiểm tra tự động:** mỗi pull request vào `develop` hoặc `main` chạy test của API (trên một Postgres tạm) và kiểm tra kiểu + build trang web (`.github/workflows/checks.yml`).

### Staging

Môi trường `staging` trong cùng dự án tự triển khai `develop` mỗi lần merge, để thử thay đổi trên máy chủ thật trước khi lên trang đang chạy.
Địa chỉ: https://web-staging-staging-0d68f7e3.up.railway.app (quản trị ở `/admin`).

| Service | Nguồn | Ghi chú |
| --- | --- | --- |
| `web-staging` | `develop`, thư mục `/web` | có tên miền công khai, cổng 3000 |
| `api-staging` | `develop`, `api/Dockerfile` | chỉ mạng nội bộ (`api-staging.railway.internal`); volume `api-staging-media` ở `/data` |
| `Postgres-zDEl` | template của Railway | cơ sở dữ liệu riêng, tách khỏi bản thật |

`web-staging`: `NUXT_API_BASE=http://${{api-staging.RAILWAY_PRIVATE_DOMAIN}}:8080`, `NUXT_SITE_ENV=staging` (không cho Google lập chỉ mục), khóa thử Turnstile luôn qua của Cloudflare.
`api-staging`: khóa bí mật Turnstile thử tương ứng, tài khoản `Admin__*` riêng và không có `Mail__*`, nên khi thử không gửi email cho khách thật.

Tự triển khai cần **cài đặt Railway GitHub App** cho repo (GitHub → Settings → Applications → Installed GitHub Apps → Railway), không chỉ cấp quyền. Nếu thiếu, Railway vẫn build khi được yêu cầu nhưng không tự chạy khi merge.

## Giấy phép

Mã nguồn công khai để xem, nhưng không kèm giấy phép sử dụng: giữ mọi quyền. Tên, logo và hình ảnh thuộc về The Fit.
