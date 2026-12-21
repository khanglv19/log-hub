# Kiến trúc LogHub

Tài liệu thiết kế đầy đủ (đã duyệt ngày 21/12/2026) nằm ở bản Claude Doc của dự án. File này tóm tắt những gì đã có trong code.

## Kiểu kiến trúc

| Kiểu | Áp dụng | Trong code |
| --- | --- | --- |
| Modular Monolith | Một tiến trình `LogHub.Api`, bốn module Ingestion, Query, Alerting, Management | `src/Modules/*`, mỗi module tự đăng ký service và endpoint qua `AddXxxModule` / `MapXxxEndpoints` |
| Event-Driven | Hàng đợi trong bộ nhớ giữa API và bộ ghi; Change Streams cho live tail, bộ đánh giá cảnh báo và bộ gửi Telegram | `IngestionQueue` (Channel), `LogBatchWriter`, `LiveTailService`, `AlertEvaluator`, `AlertNotifier` |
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
| `alert_rules` | thường | `name` |
| `alerts` | thường | `firedAt`, `{status, firedAt}`, `{notification.status, notification.nextAttemptAt}`, TTL `expireAt` (180 ngày) |
| `alerting_state` | thường | lưu resume token của bộ đánh giá |

`logs` không dùng time-series vì time-series không hỗ trợ Change Streams và text index. Index và collection được tạo lúc khởi động (`IMongoSchemaSetup` của từng module), chạy lại nhiều lần không lỗi.

## Trang tổng quan

`GET /api/v1/stats/overview` chạy ba truy vấn song song:

- Biểu đồ: `$dateTrunc` trên time-series `log_metrics` (đã đếm sẵn theo phút × app × env × mức), độ rộng cột tự chọn theo khoảng thời gian (1 phút đến 1 ngày), cột trống được điền 0.
- Theo ứng dụng: gom `log_metrics` theo `meta.app`.
- Lỗi lặp lại nhiều nhất: gom `logs` mức Error/Fatal theo `tplHash` (hash của message template, hoặc của message đã thay số bằng `#`).

## Live tail

`GET /api/v1/logs/stream` trả Server-Sent Events. Mỗi kết nối mở một Change Stream trên `logs`, lọc ngay ở MongoDB (`operationType: insert`, app, env, mức, chữ cần tìm) và bỏ `props`, stack trace cho nhẹ. Không có log mới thì cứ 15 giây gửi `ping` để proxy không cắt kết nối. Giới hạn 50 kết nối cùng lúc mỗi tiến trình. BFF Next.js chuyển thẳng luồng SSE, đóng trang thì hủy luôn kết nối phía sau.

## Cảnh báo

```
logs ──Change Stream──► AlertEvaluator ──insert──► alerts ──Change Stream──► AlertNotifier ──► Telegram
         (resume token        (cửa sổ trượt,                (nhận việc nguyên tử,
          lưu ở alerting_state) cooldown nguyên tử)           gửi lại có backoff)
```

- **AlertEvaluator** mở một Change Stream trên `logs` (lọc sẵn mức thấp nhất của các luật đang bật), so từng log với các luật (`RuleMatcher`) và đếm bằng cửa sổ trượt (`SlidingWindow`, chỉ giữ tối đa `threshold` mốc thời gian). Đủ ngưỡng thì cập nhật `lastFiredAt` của luật bằng một lệnh `findOneAndUpdate` có điều kiện "đã hết thời gian im lặng": nhờ vậy dù chạy nhiều tiến trình cũng chỉ một tiến trình báo. Resume token được lưu mỗi 2 giây, khởi động lại thì đọc tiếp, không sót log. Luật đổi thì mở lại stream với bộ luật mới.
- **AlertNotifier** tách riêng việc gửi: Telegram chậm hay lỗi không làm chậm việc đánh giá. Nó nghe Change Stream của `alerts`, đồng thời cứ 30 giây quét các tin còn chờ hoặc lỗi. Mỗi tin được "nhận việc" bằng `findOneAndUpdate` (Pending → Sending) nên không bao giờ gửi trùng; lỗi thì gửi lại sau 30 giây, 1, 2, 4 phút, tối đa 5 lần.
- Token bot chỉ đọc từ biến môi trường `Telegram__BotToken`. Token nằm trong URL của Bot API nên HttpClient của Telegram tắt hẳn log.
- Giới hạn đã biết: cửa sổ trượt nằm trong bộ nhớ, khởi động lại thì đếm lại từ 0 (log không bị bỏ sót, chỉ là bộ đếm của lần cảnh báo đang dở bị reset).

## Người dùng

Hai vai trò: **Admin** sửa cấu hình (ứng dụng, key, luật, người dùng); **Viewer** xem log, tổng quan, live tail và đánh dấu cảnh báo đã xử lý. Khóa tài khoản, đổi vai trò, đặt lại hay tự đổi mật khẩu đều thu hồi mọi refresh token của người đó. Không ai tự khóa hay tự bỏ quyền Admin của mình được.

## Kiểm thử tải

Xem [load-test.md](load-test.md): 1 triệu log ở ~18.000 log/giây trên máy 4 vCPU, không mất dòng nào.
