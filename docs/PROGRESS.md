# Tiến độ LogHub

Ghi chú để tiếp tục công việc giữa các phiên làm việc. Cập nhật mỗi khi xong một mốc.

## Đã xong (21/12/2026)

- Giai đoạn 1: nhận log qua HTTP + API key, hàng đợi và ghi theo lô, tìm kiếm, quản lý ứng dụng/key, đăng nhập JWT, Serilog sink, dashboard Next.js, Docker Compose, CI.
- Giai đoạn 2: trang tổng quan có biểu đồ, live tail (Change Streams + SSE).
- Giai đoạn 3: luật cảnh báo, gửi Telegram, lịch sử cảnh báo, đánh dấu đã xử lý.
- Quản lý người dùng (Quản trị / Chỉ xem), đổi mật khẩu.
- Giai đoạn 4: kiểm thử tải 1 triệu log (~18.000 log/giây, không mất log), hướng dẫn demo trên MongoDB Atlas.
- HardwareHub đã gửi log vào LogHub qua `LogHub.Serilog.Sink` (nhánh đã gộp vào main của hardware-hub).
- Tài liệu dự án dạng Word: `docs/LogHub-tai-lieu-du-an.docx` (nguồn ở `docs/docgen`).

## Chưa làm / việc còn mở

- Telegram mới thử bằng bot giả (máy làm việc của Claude không gọi được api.telegram.org). Khang cần thử với bot thật.
- Chưa demo thật trên Atlas (đã có `deploy/docker-compose.atlas.yml` và `docs/deploy-atlas.md`).
- Sink chưa đưa lên nuget.org (cần tài khoản của Khang).
- Hướng phát triển: xem chương 14 trong file Word (cảnh báo qua email/Slack, phân quyền theo ứng dụng, hàng đợi bền vững, sink cho Java...).
