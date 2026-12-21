# Demo LogHub trên MongoDB Atlas

Bản chạy hằng ngày dùng MongoDB 9.0 trong Docker. Để có bản demo online (gửi link cho nhà tuyển dụng), có thể thay MongoDB bằng Atlas Free.

## LogHub có chạy được trên Atlas Free không?

Có. Những gì LogHub cần đều có trên Atlas Free ([giới hạn chính thức](https://www.mongodb.com/docs/atlas/reference/free-shared-limitations/)):

| LogHub cần | Atlas Free |
| --- | --- |
| Replica set cho Change Streams (live tail, cảnh báo) | Luôn là replica set 3 node |
| Time-series (`log_metrics`), `$dateTrunc`, TTL, text index | Có (MongoDB 8.0) |
| Dung lượng | **0,5 GB** cả dữ liệu lẫn index |
| Thông lượng | **100 thao tác/giây**, 10 GB truyền dữ liệu mỗi 7 ngày |
| `allowDiskUse` | Bị bỏ qua (sort trong bộ nhớ tối đa 32 MB) |

Vì giới hạn dung lượng và thông lượng, bản demo nên nhận ít log: đặt thời gian lưu ngắn cho ứng dụng (vd Debug 1 ngày, Info 3 ngày, Warning+ 7 ngày) và đừng chạy kiểm thử tải lên Atlas. `docker-compose.atlas.yml` đã đặt sẵn ghi theo lô thưa hơn và giới hạn 500 log/giây mỗi key.

## Các bước

1. **Tạo cluster:** đăng nhập [cloud.mongodb.com](https://cloud.mongodb.com), tạo project, chọn **Free**, chọn vùng gần (vd Singapore).
2. **Tạo user CSDL:** Database Access → Add New Database User, quyền `readWrite` trên database `loghub`. Đặt mật khẩu mạnh.
3. **Cho phép kết nối:** Network Access → Add IP Address, thêm IP của máy chạy LogHub (không nên mở `0.0.0.0/0`).
4. **Lấy chuỗi kết nối:** Connect → Drivers, có dạng `mongodb+srv://<user>:<password>@<cluster>.mongodb.net/?retryWrites=true&w=majority`.
5. **Điền vào `deploy/.env`** (file này không được commit):
   ```
   LOGHUB_MONGO_URI=mongodb+srv://...
   LOGHUB_JWT_SIGNING_KEY=...
   LOGHUB_ADMIN_PASSWORD=...
   LOGHUB_DASHBOARD_URL=https://loghub.ten-mien-cua-ban
   LOGHUB_INSECURE_COOKIES=false
   ```
6. **Chạy:**
   ```bash
   docker compose -f deploy/docker-compose.atlas.yml --env-file deploy/.env up -d --build
   ```
   Lúc khởi động, LogHub tự tạo collection, index, time-series và tài khoản admin trên Atlas.

## Đưa lên Internet

Chạy compose trên một máy chủ nhỏ (VPS 1 vCPU, 1 GB RAM là đủ cho demo) rồi đặt reverse proxy có HTTPS phía trước (vd Caddy: `caddy reverse-proxy --from loghub.ten-mien --to localhost:3000`). Khi có HTTPS thì đặt `LOGHUB_INSECURE_COOKIES=false` để cookie đăng nhập chỉ gửi qua HTTPS.

Chỉ cần mở cổng của dashboard. Cổng 5080 chỉ cần mở nếu ứng dụng bên ngoài gửi log trực tiếp vào API.

## Lưu ý bảo mật

- Repo đang public: chuỗi kết nối Atlas, token bot Telegram, khóa JWT chỉ nằm trong `deploy/.env` hoặc biến môi trường của máy chủ, không bao giờ trong code.
- Tạo tài khoản **Chỉ xem** (màn hình Người dùng) cho người xem demo, đừng đưa tài khoản admin.
