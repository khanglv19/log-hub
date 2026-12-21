# Kiểm thử tải

Công cụ: `tools/LogHub.LoadTest` (console .NET). Nó gửi log giả lập (đơn hàng, có template, properties, traceId) với nhiều luồng song song, gặp `429` thì đợi theo `Retry-After` rồi gửi lại đúng request đó, giống Serilog sink thật.

```bash
dotnet run -c Release --project tools/LogHub.LoadTest -- \
  --url http://localhost:5080 --key lh_test_xxx --total 1000000 --batch 1000 --concurrency 8
```

## Kết quả (21/12/2026)

Máy chạy: 4 vCPU, 16 GB RAM, Linux. MongoDB 9.0 (replica set một node) trong Docker trên cùng máy, LogHub.Api bản Release. Giới hạn theo key được nâng lên để đo sức chứa của chính API (`Ingestion__LogsPerSecondPerKey=1000000`).

| Lần chạy | Log | Thời gian | Thông lượng | Độ trễ request p50 / p95 / p99 | 429 (hàng đợi đầy) |
| --- | --- | --- | --- | --- | --- |
| 500 log/request, 8 luồng | 200.000 | 7,5 giây | ~26.500 log/giây | 35 / 98 / 262 ms | 8 |
| 1.000 log/request, 8 luồng | 1.000.000 | 54,8 giây | ~18.200 log/giây | 21 / 105 / 166 ms | 80 |

Sau mỗi lần chạy, `GET /api/v1/ingestion/status` báo `written` bằng đúng số log đã nhận, `failed = 0`, và đếm trực tiếp trong MongoDB khớp: **không mất log nào**. Các lần `429` là cơ chế chống quá tải hoạt động đúng: khi hàng đợi 100.000 log đầy, API từ chối cả lô thay vì nhận rồi làm rơi, client đợi rồi gửi lại.

Thông lượng giảm ở lần 1 triệu log vì collection lớn dần, mỗi lần ghi phải cập nhật 7 index (trong đó có text index). Đây là đánh đổi có chủ ý: tìm kiếm nhanh hơn, ghi chậm hơn một chút.

## Truy vấn khi đã có 1,2 triệu log

| Truy vấn | Thời gian |
| --- | --- |
| 100 log mới nhất | 2 ms |
| Lọc app + mức Error, 100 dòng | 15 ms |
| Tìm theo nội dung (text index) | 3 ms |
| Trang Tổng quan 24 giờ (biểu đồ + theo app + top lỗi) | ~0,5 giây |

Biểu đồ đọc từ `log_metrics` (đếm sẵn theo phút) nên gần như không tốn gì; phần tốn nhất của trang Tổng quan là gom "lỗi lặp lại nhiều nhất" trên khoảng 48.000 log Error/Fatal.

Dung lượng: 1,2 triệu log chiếm khoảng 118 MB trên đĩa (dữ liệu nén) và 613 MB index, phần lớn là text index. Nếu cần tiết kiệm, có thể bỏ text index và tìm bằng Atlas Search khi lên Atlas bản trả phí.
