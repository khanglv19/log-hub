# LogHub: ghi chú cho người (và Claude) phát triển tiếp

Đọc trước: `docs/LogHub-tai-lieu-du-an.docx` (toàn bộ dự án: kiến trúc, API, frontend, CSDL, cài đặt, sử dụng), `docs/architecture.md`, `docs/PROGRESS.md`.
Trao đổi với chủ dự án (Khang) bằng tiếng Việt đơn giản.

## Lệnh

- Chạy cả hệ thống: `docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build` (API :5080, dashboard :3000)
- Build: `dotnet build LogHub.slnx`
- Unit test + test kiến trúc: `dotnet test tests/LogHub.UnitTests`
- Integration test (cần Docker, dùng Testcontainers MongoDB): `dotnet test tests/LogHub.IntegrationTests`
- Dashboard: `cd web && npm install && npm run dev` (đọc `web/AGENTS.md`: Next.js 16 khác bản cũ)
- Kiểm thử tải: `tools/LogHub.LoadTest` (kết quả ở `docs/load-test.md`)
- Tạo lại file Word: `cd docs/docgen && npm install && npm run build`

## Quy ước

- Repo PUBLIC: không bao giờ commit bí mật. Khóa JWT, mật khẩu admin, token bot Telegram, chuỗi Atlas chỉ đọc từ biến môi trường (`deploy/.env` đã gitignore; mẫu ở `deploy/.env.example`).
- Modular Monolith: 4 module Ingestion, Query, Alerting, Management chỉ dùng chung `LogHub.Shared`, không tham chiếu nhau (`ModuleBoundaryTests` sẽ đỏ nếu sai). Mỗi module tự có `AddXxxModule` / `MapXxxEndpoints`.
- Trong module chia Api → Application → (Domain) → Infrastructure.
- Phản ứng theo sự kiện dùng MongoDB Change Streams (live tail, AlertEvaluator, AlertNotifier); cần replica set `rs0`.
- `logs` là collection thường (không phải time-series) vì cần Change Streams, text index và TTL theo từng log (`expireAt`). Đếm số liệu ở `log_metrics` (time-series).
- Phân trang keyset (`ts`, `_id`), không dùng skip.
- Dashboard gọi API qua BFF `web/src/app/api/backend/[...path]/route.ts`; token nằm trong cookie httpOnly `lh_at`/`lh_rt`.
- Lỗi trả về dạng ProblemDetails, thông báo tiếng Việt.
- Sửa tính năng thì cập nhật luôn `docs/PROGRESS.md`, README và file Word (qua `docs/docgen`).
- `.gitignore` của dotnet: mục `[Ll]ogs/` phải neo gốc (`/[Ll]ogs/`), nếu không sẽ bỏ sót thư mục code tên Logs.
