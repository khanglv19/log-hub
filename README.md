# LogHub

Hệ thống log tập trung: các phần mềm khác gửi log về một nơi, LogHub lưu vào MongoDB, cho tìm kiếm, xem trực tiếp, thống kê và nhắn Telegram ngay khi có lỗi. Ứng dụng đầu tiên gửi log vào là [HardwareHub](https://github.com/khanglv19/hardware-hub).

**Công nghệ:** ASP.NET Core (.NET 10) · MongoDB 9.0 (replica set) · Next.js 16 + TypeScript + Tailwind · Serilog · Docker Compose · xUnit + Testcontainers

![Trang tổng quan](docs/images/overview.png)

## Tính năng

- **Nhận log** qua HTTP với API key riêng cho từng ứng dụng, giới hạn tốc độ theo key, ghi theo lô; gói **Serilog sink** cho ứng dụng .NET.
- **Tìm kiếm log**: lọc theo ứng dụng, môi trường, mức độ, thời gian, nội dung, traceId, cùng mẫu log; phân trang keyset.
- **Tổng quan**: biểu đồ số log theo mức độ, ứng dụng lỗi nhiều, lỗi lặp lại nhiều nhất.
- **Live tail**: log mới hiện ngay trên trình duyệt (MongoDB Change Streams + Server-Sent Events).
- **Cảnh báo**: luật "có N log mức X trong M phút", thời gian im lặng chống spam, gửi Telegram, lịch sử và đánh dấu đã xử lý.
- **Quản lý**: ứng dụng, API key, thời gian lưu log theo mức độ (TTL), người dùng Quản trị / Chỉ xem.
- **Đã kiểm thử tải**: 1 triệu log, ~18.000 log/giây trên máy 4 vCPU, không mất dòng nào ([docs/load-test.md](docs/load-test.md)).

| Tìm kiếm log | Cảnh báo |
| --- | --- |
| ![Tìm kiếm log](docs/images/explorer.png) | ![Cảnh báo](docs/images/alerts.png) |

## Kiến trúc

Modular Monolith + Event-Driven + N-tier trong từng module, frontend tách riêng. Chi tiết: [docs/architecture.md](docs/architecture.md).

```
Ứng dụng (.NET + LogHub.Serilog.Sink, hoặc HTTP)
        │  POST /api/v1/logs  (X-Api-Key)
        ▼
┌───────────────── LogHub.Api (một tiến trình) ─────────────────┐
│ Ingestion:  kiểm tra key → hàng đợi → ghi theo lô             │
│ Query:      tìm kiếm, thống kê, live tail (SSE)               │──► MongoDB (logs, log_metrics, alerts, ...)
│ Alerting:   Change Stream logs → luật → alerts → Telegram     │◄── Change Streams
│ Management: ứng dụng, API key, người dùng, đăng nhập JWT      │
└───────────────────────────────────────────────────────────────┘
        ▲  REST + SSE (BFF proxy, cookie httpOnly)
        │
   Dashboard Next.js
```

## Chạy thử nhanh bằng Docker

```bash
cp deploy/.env.example deploy/.env      # điền LOGHUB_JWT_SIGNING_KEY và LOGHUB_ADMIN_PASSWORD
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build
```

- Dashboard: http://localhost:3000 (đăng nhập `admin` với mật khẩu đã đặt)
- API: http://localhost:5080, kiểm tra sức khỏe tại `/health`
- Muốn nhận cảnh báo qua Telegram: tạo bot bằng @BotFather, điền token vào `LOGHUB_TELEGRAM_BOT_TOKEN` trong `deploy/.env`, chạy lại lệnh trên, rồi thêm luật ở trang **Cảnh báo**.
- Chạy với MongoDB Atlas để demo online: [docs/deploy-atlas.md](docs/deploy-atlas.md).

## Chạy để phát triển

```bash
# 1. Chỉ MongoDB trong Docker
docker compose -f deploy/docker-compose.yml up -d logsys-mongo

# 2. API (http://localhost:5080, tài liệu API tại /scalar)
dotnet run --project src/LogHub.Api
#   Lần chạy đầu tạo tài khoản admin; mật khẩu tự sinh được in ra console,
#   hoặc đặt trước: Seed__AdminPassword=... dotnet run --project src/LogHub.Api

# 3. Dashboard (http://localhost:3000)
cd web && npm install && npm run dev
```

## Gửi log từ ứng dụng .NET

Tạo ứng dụng và API key trên màn hình **Ứng dụng & API key**, rồi thêm vào `appsettings.json`:

```json
"Serilog": {
  "Using": [ "LogHub.Serilog.Sink" ],
  "WriteTo": [
    { "Name": "LogHub", "Args": { "serverUrl": "http://localhost:5080", "apiKey": "lh_live_xxx" } }
  ]
}
```

Ví dụ chạy được: `dotnet run --project samples/LogHub.Sample -- http://localhost:5080 lh_test_xxx`. Ứng dụng viết bằng ngôn ngữ khác gọi thẳng HTTP:

```bash
curl -X POST http://localhost:5080/api/v1/logs \
  -H "X-Api-Key: lh_live_xxx" -H "Content-Type: application/json" \
  -d '[{"level":"Error","message":"Không lưu được hóa đơn HD000123","properties":{"InvoiceNo":"HD000123"}}]'
```

## Test

```bash
dotnet test     # unit test, test kiến trúc, integration test với MongoDB thật (cần Docker)
```

## Cấu trúc thư mục

```
src/LogHub.Api              Host: cấu hình, xác thực, OpenAPI
src/LogHub.Shared           MongoDB, LogDocument, hợp đồng dùng chung giữa các module
src/Modules/LogHub.*        Ingestion, Query, Alerting, Management (mỗi module: Api / Application / Infrastructure)
src/LogHub.Serilog.Sink     Gói Serilog sink cho ứng dụng .NET
web/                        Dashboard Next.js
tests/                      Unit, kiến trúc, integration (Testcontainers)
samples/LogHub.Sample       Ứng dụng console mẫu gửi log
tools/LogHub.LoadTest       Công cụ kiểm thử tải
deploy/                     docker-compose (MongoDB trong Docker hoặc Atlas)
```

## Lộ trình

- [x] Giai đoạn 1: nhận log, API key, tìm kiếm, Serilog sink, nối HardwareHub
- [x] Giai đoạn 2: trang tổng quan (biểu đồ từ `log_metrics`), top lỗi lặp lại, live tail
- [x] Giai đoạn 3: cảnh báo qua Change Streams và Telegram
- [x] Giai đoạn 4: quản lý người dùng, kiểm thử tải, hướng dẫn demo trên MongoDB Atlas
