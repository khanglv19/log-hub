# Kiến trúc LogHub

Tài liệu thiết kế đầy đủ (đã duyệt ngày 21/12/2026) nằm ở bản Claude Doc của dự án. File này tóm tắt những gì đã có trong code.

## Kiểu kiến trúc

| Kiểu | Áp dụng | Trong code |
| --- | --- | --- |
| Modular Monolith | Một tiến trình `LogHub.Api`, các module Ingestion, Query, Management (Alerting ở giai đoạn 3) | `src/Modules/*`, mỗi module tự đăng ký service và endpoint qua `AddXxxModule` / `MapXxxEndpoints` |
| Event-Driven | API nhận log đẩy vào hàng đợi trong bộ nhớ, bộ ghi nền ghi theo lô; giai đoạn 3 dùng Change Streams | `IngestionQueue` (Channel), `LogBatchWriter` (BackgroundService) |
| N-tier | Mỗi module chia Api → Application → Infrastructure | thư mục con trong từng module |
| Tách frontend/backend | Next.js gọi API qua BFF proxy, token nằm trong cookie httpOnly | `web/src/app/api/backend/[...path]/route.ts` |

Ranh giới module được kiểm tra tự động: `tests/LogHub.UnitTests/Architecture/ModuleBoundaryTests.cs` bắt lỗi nếu một module tham chiếu module khác. Các module chỉ dùng chung `LogHub.Shared` (kết nối MongoDB, `LogDocument`, hợp đồng `IApiKeyValidator`).

## Luồng nhận log

1. `POST /api/v1/logs` với header `X-Api-Key`, thân là mảng log (tối đa 1.000 log, 1 MB).
2. `IApiKeyValidator` (Management cài đặt) kiểm tra SHA-256 của key, cache 5 phút.
3. `IngestRateLimiter`: token bucket theo key, mỗi log tốn một token (mặc định 5.000 log/giây, dồn tối đa 10.000).
4. `LogNormalizer` kiểm tra, chuẩn hóa, tính `tplHash` và `expireAt`.
5. `IngestionQueue` nhận cả lô hoặc từ chối cả lô (429 + `Retry-After`), rồi trả `202`.
6. `LogBatchWriter` gom tối đa 1.000 log hoặc 1 giây, `InsertMany` không theo thứ tự, ghi số đếm vào `log_metrics`. Lỗi thì thử lại 3 lần, vẫn lỗi thì lưu ra `failed-batches/` và tự nạp lại khi khởi động.

## MongoDB

| Collection | Loại | Index chính |
| --- | --- | --- |
| `logs` | thường | `{app, env, ts, _id}`, `{app, lvl, ts}`, `{ts, _id}`, `{traceId}` partial, `{tplHash, ts}`, text `msg` + `ex.msg` (ngôn ngữ `none`), TTL `expireAt` |
| `log_metrics` | time-series (minutes), tự xóa sau 90 ngày | — |
| `applications` | thường | unique `slug` |
| `api_keys` | thường | unique `hash`, `appId` |
| `users` | thường | unique `username` |
| `refresh_tokens` | thường | unique `hash`, TTL `expiresAt` |

`logs` không dùng time-series vì time-series không hỗ trợ Change Streams và text index. Index và collection được tạo lúc khởi động (`IMongoSchemaSetup` của từng module), chạy lại nhiều lần không lỗi.
