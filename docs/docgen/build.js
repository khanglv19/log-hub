const fs = require("fs");
const {
  Document, Packer, Paragraph, TextRun, AlignmentType, Header, Footer, PageNumber, TableOfContents, BorderStyle,
} = require("docx");
const { H1, H2, H3, P, bullets, steps, table, note, code, image, link, pageBreak, numberingConfig, FONT } = require("./lib");

const IMG = require("path").join(__dirname, "img") + "/";
const c = []; // nội dung tài liệu
const add = (...items) => items.forEach((x) => (Array.isArray(x) ? c.push(...x) : c.push(x)));

// ============================================================ BÌA
const cover = [
  new Paragraph({ spacing: { before: 2400 }, children: [] }),
  new Paragraph({ alignment: AlignmentType.CENTER, children: [new TextRun({ text: "TÀI LIỆU DỰ ÁN", font: FONT, size: 28, color: "64748B", bold: true })] }),
  new Paragraph({ alignment: AlignmentType.CENTER, spacing: { before: 240 }, children: [new TextRun({ text: "LogHub", font: FONT, size: 72, bold: true, color: "1E3A8A" })] }),
  new Paragraph({ alignment: AlignmentType.CENTER, spacing: { before: 120, after: 600 }, children: [new TextRun({ text: "Hệ thống log tập trung", font: FONT, size: 36, color: "0F172A" })] }),
  new Paragraph({ alignment: AlignmentType.CENTER, children: [new TextRun({ text: "ASP.NET Core (.NET 10) · MongoDB 9.0 · Next.js 16 · Serilog · Docker", font: FONT, size: 22, color: "475569" })] }),
  new Paragraph({ spacing: { before: 2400 }, children: [] }),
  ...[
    ["Tác giả", "Khang"],
    ["Ngày", "21/12/2026"],
    ["Phiên bản", "1.0 (hoàn thành 4 giai đoạn)"],
    ["Mã nguồn", "https://github.com/khanglv19/log-hub"],
  ].map(([k, v]) => new Paragraph({ alignment: AlignmentType.CENTER, spacing: { after: 80 }, children: [new TextRun({ text: `${k}: `, font: FONT, size: 22, bold: true }), new TextRun({ text: v, font: FONT, size: 22 })] })),
  pageBreak(),
  new Paragraph({ children: [new TextRun({ text: "Mục lục", font: FONT, size: 32, bold: true, color: "1E3A8A" })], spacing: { after: 200 } }),
  new TableOfContents("Mục lục", { hyperlink: true, headingStyleRange: "1-2" }),
  new Paragraph({ children: [new TextRun({ text: "Nếu mục lục chưa hiện số trang: trong Word bấm chuột phải vào mục lục, chọn Update Field, rồi chọn Update entire table.", font: FONT, size: 18, italics: true, color: "64748B" })] }),
];

// ============================================================ 1. GIỚI THIỆU
add(H1("1. Giới thiệu dự án"));
add(H2("1.1. Bài toán"));
add(P("Mỗi phần mềm khi chạy đều sinh ra **log**: các dòng ghi lại chuyện gì đã xảy ra, ví dụ \"Đã lưu hóa đơn 20261221.0013\" hay \"Không kết nối được SQL Server\". Khi có nhiều phần mềm (phần mềm cửa hàng HardwareHub, ví điện tử Mini Bank, ...), log nằm rải rác trong từng file trên từng máy. Điều đó gây ra mấy khó khăn:"));
add(bullets([
  "Muốn biết vì sao một hóa đơn không lưu được thì phải mở đúng máy, đúng file, rồi tìm thủ công trong hàng nghìn dòng.",
  "Không ai biết có lỗi cho tới khi khách hàng gọi điện phàn nàn.",
  "Không có cái nhìn tổng quan: hôm nay ứng dụng nào lỗi nhiều nhất, lỗi nào lặp đi lặp lại.",
  "File log phình to theo thời gian, phải tự đi xóa.",
]));
add(H2("1.2. LogHub làm gì"));
add(P("**LogHub là hệ thống log tập trung.** Các phần mềm gửi log về một nơi duy nhất qua mạng. LogHub lưu log vào MongoDB và cung cấp một trang web (dashboard) để:"));
add(bullets([
  "**Tìm kiếm** log theo ứng dụng, môi trường, mức độ, thời gian, nội dung, mã truy vết (traceId).",
  "**Xem tổng quan**: biểu đồ số log theo thời gian, ứng dụng nào lỗi nhiều, lỗi nào lặp lại nhiều nhất.",
  "**Xem trực tiếp (live tail)**: log mới hiện ngay trên màn hình khi ứng dụng vừa ghi.",
  "**Cảnh báo**: đặt luật, ví dụ \"có từ 5 lỗi trong 10 phút ở ví điện tử thì nhắn Telegram cho tôi\".",
  "**Tự dọn dẹp**: log cũ tự xóa theo thời hạn đặt cho từng mức độ (ví dụ Debug giữ 3 ngày, Information 30 ngày, Warning trở lên 90 ngày).",
]));
add(note([
  "**Ví dụ thực tế:** HardwareHub (phần mềm cửa hàng vật tư điện nước, kim khí) đã được nối vào LogHub. Khi máy in hóa đơn ở cửa hàng bị lỗi, LogHub nhận log Error, nhắn Telegram cho chủ cửa hàng trong vài giây, và người phát triển mở dashboard là thấy ngay lỗi xảy ra lúc nào, trên máy nào, bao nhiêu lần.",
], "ok"));
add(H2("1.3. Ai dùng LogHub"));
add(table(["Đối tượng", "Dùng để làm gì"], [
  ["Lập trình viên", "Tìm nguyên nhân lỗi, xem log trực tiếp khi thử tính năng mới, theo dõi một yêu cầu qua nhiều dịch vụ bằng traceId."],
  ["Người vận hành / chủ cửa hàng", "Nhận tin Telegram khi phần mềm gặp lỗi, xem trang tổng quan để biết hệ thống có ổn không."],
  ["Quản trị viên LogHub", "Thêm ứng dụng, cấp API key, đặt thời hạn lưu log, tạo luật cảnh báo, quản lý tài khoản."],
  ["Nhà tuyển dụng (portfolio)", "Xem một dự án có kiến trúc rõ ràng, có test, có kiểm thử tải, có tài liệu."],
], [1, 3]));
add(H2("1.4. Phạm vi"));
add(P("**Có trong phiên bản này:** nhận log qua HTTP, gói Serilog sink cho .NET, tìm kiếm, tổng quan, live tail, cảnh báo qua Telegram, quản lý ứng dụng, API key, người dùng, chạy bằng Docker hoặc MongoDB Atlas."));
add(P("**Chưa làm (để dành cho sau):** thu thập log từ file có sẵn (agent), cảnh báo qua email hoặc Slack, phân quyền theo từng ứng dụng, chạy nhiều máy chủ LogHub cùng lúc có cân bằng tải (thiết kế đã tính trước, xem mục 13)."));
add(H2("1.5. Thuật ngữ"));
add(table(["Thuật ngữ", "Giải thích dễ hiểu"], [
  ["Log", "Một dòng ghi lại sự kiện trong phần mềm: thời gian, mức độ, nội dung, thông tin kèm theo."],
  ["Mức độ (level)", "Độ nghiêm trọng của log, từ thấp tới cao: Verbose, Debug, Information, Warning, Error, Fatal."],
  ["Message template", "Mẫu câu log có chỗ trống, ví dụ \"Đã lưu hóa đơn {InvoiceNo}\". Nhờ mẫu, LogHub gom được các log \"cùng loại\" dù số hóa đơn khác nhau."],
  ["Ứng dụng (app)", "Một phần mềm gửi log vào LogHub, có mã ngắn (slug) như `hardwarehub`."],
  ["Môi trường (env)", "Nơi phần mềm chạy: production (thật), staging (thử nghiệm), development (máy lập trình)."],
  ["API key", "Chuỗi bí mật ứng dụng gửi kèm mỗi lần gửi log để LogHub biết log của ai. Dạng `lh_live_...` hoặc `lh_test_...`."],
  ["TTL", "Time To Live: MongoDB tự xóa tài liệu khi tới thời điểm hết hạn."],
  ["Change Stream", "Tính năng của MongoDB cho phép \"lắng nghe\" dữ liệu mới được ghi vào một collection, giống như đăng ký nhận thông báo."],
  ["SSE (Server-Sent Events)", "Cách máy chủ đẩy dữ liệu liên tục xuống trình duyệt qua một kết nối HTTP giữ mở. Dùng cho live tail."],
  ["BFF (Backend For Frontend)", "Lớp máy chủ nhỏ nằm cạnh giao diện web, nhận yêu cầu từ trình duyệt rồi gọi tiếp API thật. Giúp giấu token khỏi trình duyệt."],
  ["JWT", "JSON Web Token: \"vé\" đăng nhập có chữ ký, API đọc vé để biết ai đang gọi và có quyền gì."],
  ["Replica set", "Nhóm máy chủ MongoDB sao chép dữ liệu cho nhau. Change Stream bắt buộc phải chạy trên replica set (LogHub dùng replica set một node khi chạy trên máy cá nhân)."],
], [1, 3]));

// ============================================================ 2. TÍNH NĂNG
add(H1("2. Tính năng"));
add(table(["Nhóm", "Tính năng", "Ghi chú"], [
  ["Nhận log", "API `POST /api/v1/logs` nhận tối đa 1.000 log mỗi lần (1 MB)", "Trả về ngay (202), ghi xuống CSDL ở nền theo lô"],
  ["", "Xác thực bằng API key theo ứng dụng và môi trường", "Chỉ lưu bản băm SHA-256 của key"],
  ["", "Giới hạn tốc độ theo key (mặc định 5.000 log/giây)", "Vượt thì trả 429 kèm Retry-After"],
  ["", "Gói `LogHub.Serilog.Sink` cho ứng dụng .NET", "Tự gom lô, tự gửi lại khi LogHub tạm thời không phản hồi"],
  ["Tìm kiếm", "Lọc theo app, env, mức độ, thời gian, nội dung, traceId, nguồn, cùng mẫu", "Bộ lọc nằm trên URL, gửi link được cho người khác"],
  ["", "Xem chi tiết: message, mẫu log, exception, thuộc tính", "Nút \"Các lần xảy ra cùng mẫu\""],
  ["", "Phân trang keyset, cuộn tới đâu tải tới đó", "Nhanh kể cả khi có hàng triệu log"],
  ["Tổng quan", "Biểu đồ cột chồng số log theo mức độ", "Tự chọn độ rộng cột: 1 phút tới 1 ngày"],
  ["", "Bảng theo ứng dụng, top 10 lỗi lặp lại", "Tự làm mới mỗi phút"],
  ["Live tail", "Log mới hiện ngay, có lọc, tạm dừng, xóa màn hình", "MongoDB Change Stream + SSE"],
  ["Cảnh báo", "Luật: app, env, mức tối thiểu, chứa chữ, ngưỡng N log trong M phút", "Thời gian im lặng chống nhắn liên tục"],
  ["", "Gửi Telegram, nút tìm chat và gửi thử", "Gửi lại tự động khi lỗi"],
  ["", "Lịch sử cảnh báo, đánh dấu đã xử lý", "Số cảnh báo đang mở hiện trên menu"],
  ["Quản lý", "Ứng dụng, API key (tạo, thu hồi), thời hạn lưu log", "Key chỉ hiện một lần lúc tạo"],
  ["", "Người dùng: Quản trị / Chỉ xem, khóa tài khoản, đặt lại mật khẩu", "Tự đổi mật khẩu"],
  ["Vận hành", "Docker Compose một lệnh, hướng dẫn chạy với MongoDB Atlas", "Kiểm thử tải 1 triệu log"],
], [1, 2.6, 2.2]));

// ============================================================ 3. CÔNG NGHỆ
add(H1("3. Công nghệ sử dụng"));
add(P("Bảng dưới liệt kê từng công nghệ, dùng vào việc gì trong LogHub và vì sao chọn nó."));
add(table(["Công nghệ", "Phiên bản", "Dùng để làm gì", "Vì sao chọn"], [
  ["C# / .NET", "10 (LTS)", "Ngôn ngữ và nền tảng backend", "Hỗ trợ dài hạn, hiệu năng cao, quen thuộc với HardwareHub"],
  ["ASP.NET Core Minimal API", "10", "Xây REST API và SSE", "Gọn, nhanh, có sẵn xác thực, giới hạn tốc độ, OpenAPI"],
  ["MongoDB", "9.0 (Atlas: 8.0)", "Lưu log, thống kê, cảnh báo, cấu hình", "Log có cấu trúc không cố định (properties khác nhau), có TTL, time-series, text index, Change Streams"],
  ["MongoDB.Driver", "3.14", "Thư viện C# kết nối MongoDB", "Driver chính thức"],
  ["System.Threading.Channels", "có sẵn", "Hàng đợi trong bộ nhớ giữa API và bộ ghi", "Nhanh, an toàn đa luồng, có giới hạn sức chứa"],
  ["JWT Bearer + PasswordHasher", "10", "Đăng nhập dashboard, băm mật khẩu (PBKDF2)", "Chuẩn của ASP.NET Core"],
  ["Serilog", "4.1+", "Ghi log của chính LogHub; nền tảng cho gói sink", "Thư viện log phổ biến nhất của .NET, hỗ trợ log có cấu trúc"],
  ["Scalar + OpenAPI", "3.6", "Trang tài liệu API tương tác (chế độ dev)", "Thử API ngay trên trình duyệt"],
  ["Next.js (App Router)", "16.5", "Dashboard web và lớp BFF", "React + server trong cùng dự án, route handler làm proxy, build gọn (standalone)"],
  ["React", "19", "Giao diện", "Hệ sinh thái lớn"],
  ["TypeScript", "5", "Ngôn ngữ frontend", "Bắt lỗi kiểu dữ liệu khi viết code"],
  ["TanStack Query", "5", "Gọi API, cache, tự làm mới, phân trang vô hạn", "Bớt code quản lý trạng thái tải dữ liệu"],
  ["Tailwind CSS", "4.3", "Giao diện", "Viết style nhanh, nhất quán"],
  ["lucide-react", "1.x", "Biểu tượng", "Nhẹ, đẹp"],
  ["Telegram Bot API", "—", "Gửi tin cảnh báo", "Miễn phí, chủ dự án dùng Telegram hằng ngày"],
  ["Docker + Docker Compose", "—", "Đóng gói và chạy MongoDB, API, web bằng một lệnh", "Cài đặt giống nhau trên mọi máy"],
  ["xUnit, NetArchTest", "2.9, 1.3", "Unit test, test kiến trúc", "Kiểm tra logic và ranh giới module"],
  ["Testcontainers", "4.17", "Integration test với MongoDB thật trong Docker", "Test sát thực tế, không cần cài MongoDB"],
  ["GitHub Actions", "—", "CI: build, test, đóng gói, build Docker mỗi lần đẩy code", "Có sẵn trên GitHub"],
], [1.5, 0.9, 2, 2.2]));

// ============================================================ 4. KIẾN TRÚC
add(H1("4. Kiến trúc hệ thống"));
add(H2("4.1. Kiến trúc tổng thể"));
add(image(IMG + "diagram-arch.png", "Hình 4.1. Kiến trúc tổng thể LogHub"));
add(P("LogHub có ba phần chạy riêng: **MongoDB** (lưu trữ), **LogHub.Api** (toàn bộ xử lý phía server) và **Dashboard Next.js** (giao diện). Các ứng dụng gửi log thẳng vào LogHub.Api. Người dùng chỉ làm việc với dashboard, dashboard gọi API thay họ."));
add(H2("4.2. Các kiểu kiến trúc được áp dụng"));
add(table(["Kiểu kiến trúc", "Áp dụng thế nào trong LogHub", "Lợi ích"], [
  ["Modular Monolith", "Một tiến trình duy nhất (LogHub.Api) nhưng chia 4 module độc lập: Ingestion, Query, Alerting, Management. Module không được gọi thẳng nhau, chỉ dùng chung LogHub.Shared.", "Triển khai đơn giản như monolith, nhưng code tách bạch như microservices. Sau này muốn tách một module ra dịch vụ riêng thì ít phải sửa."],
  ["Event-Driven", "Hàng đợi trong bộ nhớ giữa API và bộ ghi; Change Streams để live tail, đánh giá cảnh báo và gửi Telegram phản ứng ngay khi có dữ liệu mới.", "API trả lời nhanh, phần xử lý chậm (ghi CSDL, gửi Telegram) chạy nền, lỗi ở một khâu không làm nghẽn khâu khác."],
  ["N-tier (phân lớp) trong từng module", "Api (endpoint) → Application (nghiệp vụ, service) → Infrastructure (MongoDB, Telegram, tiến trình nền). Alerting có thêm Domain (tài liệu, trạng thái).", "Dễ đọc, dễ test: logic nghiệp vụ thuần (như RuleMatcher, SlidingWindow) test được mà không cần CSDL."],
  ["Frontend tách riêng + BFF", "Next.js là ứng dụng riêng, gọi API qua lớp BFF của chính nó, token nằm trong cookie httpOnly.", "Trình duyệt không bao giờ giữ token, giảm rủi ro bị đánh cắp phiên đăng nhập (XSS)."],
], [1.2, 2.6, 2.2]));
add(note("**Vì sao không làm Microservices?** LogHub do một người phát triển và chạy trên một máy. Microservices sẽ thêm chi phí mạng, triển khai, giám sát mà chưa mang lại lợi ích. Modular Monolith giữ được ranh giới rõ ràng (có test tự động kiểm tra) và để ngỏ đường tách dịch vụ khi thật sự cần."));
add(H2("4.3. Các module"));
add(table(["Module", "Trách nhiệm", "API chính", "Tiến trình nền"], [
  ["Ingestion", "Nhận log, kiểm tra key, giới hạn tốc độ, chuẩn hóa, xếp hàng, ghi theo lô, đếm thống kê", "`POST /api/v1/logs`\n`GET /api/v1/ingestion/status`", "LogBatchWriter"],
  ["Query", "Tìm kiếm, xem chi tiết, thống kê tổng quan, live tail", "`GET /api/v1/logs`\n`GET /api/v1/logs/{id}`\n`GET /api/v1/logs/stream`\n`GET /api/v1/stats/overview`", "—"],
  ["Alerting", "Luật cảnh báo, đánh giá log mới, lịch sử, gửi Telegram", "`/api/v1/alert-rules`\n`/api/v1/alerts`\n`/api/v1/alerting/telegram`", "AlertEvaluator, AlertNotifier"],
  ["Management", "Ứng dụng, API key, người dùng, đăng nhập", "`/api/v1/apps`\n`/api/v1/users`\n`/api/v1/auth`", "AdminSeeder (tạo admin lần đầu)"],
  ["Shared", "Kết nối MongoDB, LogDocument, tên collection, hợp đồng dùng chung (IApiKeyValidator, quyền)", "—", "MongoSchemaInitializer (tạo collection, index)"],
], [1, 2.2, 2.2, 1.4]));
add(P("Ví dụ về cách các module \"nói chuyện\" mà không phụ thuộc nhau: Ingestion cần kiểm tra API key, nhưng API key thuộc Management. Ingestion chỉ biết interface `IApiKeyValidator` (nằm ở Shared); Management cài đặt interface đó và đăng ký vào hệ thống. Test `ModuleBoundaryTests` sẽ báo đỏ nếu ai đó lỡ tham chiếu thẳng module khác."));
add(H2("4.4. Cấu trúc thư mục"));
add(code(`log-hub/
├─ src/
│  ├─ LogHub.Api/               Host: Program.cs, cấu hình, xác thực, Dockerfile
│  ├─ LogHub.Shared/            MongoDB, LogDocument, hợp đồng dùng chung
│  ├─ LogHub.Serilog.Sink/      Gói NuGet cho ứng dụng .NET
│  └─ Modules/
│     ├─ LogHub.Ingestion/      Api / Application / Infrastructure
│     ├─ LogHub.Query/          Api / Application
│     ├─ LogHub.Alerting/       Api / Application / Domain / Infrastructure
│     └─ LogHub.Management/     Apps / Auth / Users / Infrastructure
├─ web/                         Dashboard Next.js
│  └─ src/
│     ├─ app/(dashboard)/       Các trang: overview, logs, live, alerts, apps, users
│     ├─ app/api/               BFF: auth/*, backend/[...path]
│     ├─ app/login/             Trang đăng nhập
│     ├─ components/            AppShell, biểu đồ, nút, hộp thoại...
│     ├─ lib/                   api.ts (gọi BFF), server/session.ts (cookie, token)
│     └─ proxy.ts               Chặn trang khi chưa đăng nhập
├─ tests/
│  ├─ LogHub.UnitTests/         Unit test + test kiến trúc
│  └─ LogHub.IntegrationTests/  Test với MongoDB thật (Testcontainers)
├─ samples/LogHub.Sample/       Ứng dụng console mẫu gửi log
├─ tools/LogHub.LoadTest/       Công cụ kiểm thử tải
├─ deploy/                      docker-compose.yml, docker-compose.atlas.yml, .env.example
└─ docs/                        Tài liệu, ảnh màn hình`));
add(H2("4.5. Luồng nhận log"));
add(image(IMG + "diagram-ingest.png", "Hình 4.2. Luồng nhận log"));
add(steps([
  "Ứng dụng gửi `POST /api/v1/logs` kèm header `X-Api-Key` và một mảng log (tối đa 1.000 log, 1 MB).",
  "LogHub băm key bằng SHA-256 rồi tìm trong collection `api_keys` (kết quả được cache 5 phút). Key sai hoặc đã thu hồi: trả **401**.",
  "Bộ giới hạn tốc độ (token bucket) trừ số token bằng số log. Hết token: trả **429** kèm `Retry-After`.",
  "LogNormalizer kiểm tra từng log: đọc mức độ (chấp nhận \"Error\", \"err\", \"4\"...), chặn thời gian ở tương lai quá 5 phút, tách `SourceContext`, `MachineName` ra trường riêng, tính `tplHash`, tính `expireAt` theo thời hạn của ứng dụng. Log sai định dạng bị từ chối riêng lẻ, các log khác vẫn được nhận.",
  "Cả lô được đưa vào hàng đợi (Channel, sức chứa 100.000 log). Hàng đợi đầy thì từ chối **cả lô** (429) thay vì nhận rồi làm rơi. API trả **202** cùng số log nhận/từ chối.",
  "LogBatchWriter chạy nền, gom tối đa 1.000 log hoặc mỗi 1 giây, ghi bằng `InsertMany` (không theo thứ tự để nhanh hơn), đồng thời ghi số đếm theo phút vào `log_metrics`.",
  "Ghi lỗi thì thử lại sau 200 ms, 1 s, 3 s. Vẫn lỗi thì lưu lô ra file trong thư mục `failed-batches/`; lần khởi động sau tự nạp lại. Khi tắt máy chủ, bộ ghi ghi nốt phần còn trong hàng đợi.",
]));
add(H2("4.6. Luồng xem log trực tiếp (live tail)"));
add(steps([
  "Trình duyệt mở `EventSource` tới `/api/backend/logs/stream?app=...&minLevel=...` (BFF của Next.js).",
  "BFF gắn token rồi gọi `GET /api/v1/logs/stream` của API, và chuyển thẳng luồng dữ liệu về trình duyệt (không gom vào bộ nhớ).",
  "API mở một **Change Stream** trên `logs`, lọc ngay trong MongoDB: chỉ lấy thao tác thêm mới, đúng app, env, mức độ, chứa chữ cần tìm; bỏ trường nặng (thuộc tính, stack trace).",
  "Mỗi khi có log mới, API gửi sự kiện `logs` (mảng log). Không có gì trong 15 giây thì gửi `ping` để kết nối không bị cắt.",
  "Đóng trang thì kết nối bị hủy dây chuyền: trình duyệt → BFF → API → Change Stream. Mỗi tiến trình API cho tối đa 50 kết nối cùng lúc.",
]));
add(H2("4.7. Luồng cảnh báo"));
add(image(IMG + "diagram-alert.png", "Hình 4.3. Luồng cảnh báo và live tail"));
add(P("Cảnh báo chia làm hai tiến trình nền độc lập, nối với nhau qua collection `alerts`:"));
add(H3("AlertEvaluator: quyết định khi nào báo"));
add(bullets([
  "Nạp các luật đang bật, mở Change Stream trên `logs` (chỉ lấy log từ mức thấp nhất mà các luật cần).",
  "Mỗi log mới được so với từng luật (`RuleMatcher`): đúng app? đúng env? đủ mức độ? chứa chữ cần tìm?",
  "Khớp thì đưa vào **cửa sổ trượt** (`SlidingWindow`) của luật: chỉ đếm các log trong M phút gần nhất, và chỉ giữ tối đa N mốc thời gian nên không tốn bộ nhớ.",
  "Đủ N log: thử cập nhật `lastFiredAt` của luật bằng một lệnh nguyên tử có điều kiện \"đã hết thời gian im lặng\". Cập nhật thành công mới tạo bản ghi trong `alerts`. Cách này đảm bảo dù chạy nhiều máy chủ cũng chỉ báo một lần.",
  "Vị trí đã đọc trong Change Stream (resume token) được lưu vào `alerting_state` mỗi 2 giây. Khởi động lại thì đọc tiếp từ đó, không bỏ sót log.",
  "Người dùng sửa luật: bộ đánh giá phát hiện và mở lại Change Stream với bộ luật mới.",
]));
add(H3("AlertNotifier: gửi tin"));
add(bullets([
  "Lắng nghe Change Stream của `alerts`: có cảnh báo mới cần gửi là gửi ngay.",
  "Đồng thời cứ 30 giây quét các tin còn chờ, gửi lỗi tới giờ thử lại, hoặc bị kẹt (máy chủ tắt giữa chừng).",
  "Trước khi gửi, \"nhận việc\" bằng lệnh nguyên tử chuyển trạng thái Pending → Sending, nên một tin không bao giờ bị gửi hai lần.",
  "Gửi lỗi thì thử lại sau 30 giây, 1, 2, 4 phút; tối đa 5 lần. Lỗi cuối cùng được ghi lại và hiện trên dashboard.",
  "Telegram chậm hay sập cũng không ảnh hưởng tới việc đánh giá luật, vì hai việc nằm ở hai tiến trình khác nhau.",
]));

// ============================================================ 5. BACKEND
add(H1("5. Backend (LogHub.Api)"));
add(H2("5.1. Khởi động ứng dụng"));
add(P("`Program.cs` là nơi lắp ráp mọi thứ. Mỗi module tự đăng ký service của mình qua một hàm `AddXxxModule` và tự khai báo endpoint qua `MapXxxEndpoints`, nên Program.cs rất ngắn:"));
add(code(`builder.Services.AddLogHubMongo();                         // kết nối MongoDB, quy ước đặt tên
builder.Services.AddManagementModule(builder.Configuration);
builder.Services.AddIngestionModule(builder.Configuration);
builder.Services.AddQueryModule(builder.Configuration);
builder.Services.AddAlertingModule(builder.Configuration);
// ... JWT, phân quyền, rate limiter, CORS, ProblemDetails, OpenAPI
var app = builder.Build();
app.MapManagementEndpoints();
app.MapIngestionEndpoints();
app.MapQueryEndpoints();
app.MapAlertingEndpoints();
app.Run();`));
add(P("Lúc khởi động, `MongoSchemaInitializer` chạy lần lượt `IMongoSchemaSetup` của từng module để tạo collection, index, time-series. Các lệnh này chạy lại nhiều lần không lỗi, nên không cần công cụ migration như với SQL Server."));
add(H2("5.2. Cách tổ chức code trong một module"));
add(table(["Lớp", "Chứa gì", "Ví dụ trong module Alerting"], [
  ["Api", "Khai báo endpoint: đường dẫn, quyền, gọi service, đổi kết quả thành mã HTTP", "`AlertEndpoints.cs`"],
  ["Application", "Nghiệp vụ: kiểm tra dữ liệu vào, service, DTO, logic thuần", "`AlertRuleService`, `AlertService`, `AlertValidation`, `RuleMatcher`, `SlidingWindow`, `AlertMessageFormatter`"],
  ["Domain", "Tài liệu lưu trong MongoDB và trạng thái", "`AlertRuleDocument`, `AlertDocument`, `NotificationStatus`"],
  ["Infrastructure", "Làm việc với bên ngoài: MongoDB, Telegram, tiến trình nền", "`AlertEvaluator`, `AlertNotifier`, `TelegramClient`, `AlertingSchemaSetup`"],
], [1, 2.4, 2.8]));
add(P("Một endpoint điển hình chỉ làm ba việc: kiểm tra dữ liệu, gọi service, trả kết quả:"));
add(code(`rules.MapPost("/", async (AlertRuleRequest request, AlertRuleService service, CancellationToken ct) =>
{
    var errors = AlertValidation.Validate(request);
    if (errors.Count > 0)
        return Results.ValidationProblem(errors);      // 400 kèm lỗi từng trường
    var rule = await service.CreateAsync(request, ct);
    return Results.Created($"/api/v1/alert-rules/{rule.Id}", rule);
}).RequireAuthorization(AuthPolicies.Admin);           // chỉ Quản trị được tạo luật`));
add(H2("5.3. Tiến trình chạy nền"));
add(table(["Tiến trình", "Module", "Việc làm"], [
  ["LogBatchWriter", "Ingestion", "Lấy log từ hàng đợi, ghi theo lô, ghi thống kê, thử lại, lưu file khi lỗi"],
  ["AlertEvaluator", "Alerting", "Đọc Change Stream của logs, đánh giá luật, tạo cảnh báo"],
  ["AlertNotifier", "Alerting", "Đọc Change Stream của alerts, gửi Telegram, gửi lại khi lỗi"],
  ["MongoSchemaInitializer", "Shared", "Tạo collection, index lúc khởi động"],
  ["AdminSeeder", "Management", "Tạo tài khoản admin nếu chưa có người dùng nào"],
], [1.3, 1, 3.4]));
add(P("Tất cả là `BackgroundService` của ASP.NET Core, chạy trong cùng tiến trình với API, tự dừng gọn gàng khi tắt máy chủ."));
add(H2("5.4. Xử lý lỗi và kiểm tra dữ liệu"));
add(bullets([
  "Dữ liệu vào sai: trả **400** theo chuẩn ProblemDetails (RFC 9457), có danh sách lỗi theo từng trường bằng tiếng Việt. Dashboard hiện lỗi ngay dưới ô nhập tương ứng.",
  "Chưa đăng nhập: **401**. Không đủ quyền: **403**. Không tìm thấy: **404**. Xung đột (vd tự khóa chính mình): **409**. Quá tải: **429** kèm `Retry-After`.",
  "Lỗi không lường trước: trả 500 dạng ProblemDetails, chi tiết được ghi vào log riêng của LogHub.",
  "LogHub ghi log của **chính nó** ra console và file (`logs/loghub-.log`), **không** gửi vào chính nó để tránh vòng lặp khi có sự cố.",
]));
add(H2("5.5. Cấu hình"));
add(P("Cấu hình đọc theo thứ tự: `appsettings.json` → `appsettings.{Environment}.json` → biến môi trường. Biến môi trường dùng hai dấu gạch dưới thay cho dấu hai chấm, ví dụ `Telegram:BotToken` thành `Telegram__BotToken`. Các giá trị bí mật (khóa JWT, mật khẩu admin, token Telegram, chuỗi kết nối Atlas) **chỉ** được đặt bằng biến môi trường. Bảng đầy đủ ở Phụ lục A."));

// ============================================================ 6. API
add(H1("6. Thiết kế API"));
add(H2("6.1. Quy ước chung"));
add(table(["Quy ước", "Chi tiết"], [
  ["Địa chỉ gốc", "`http://localhost:5080/api/v1/...` (có số phiên bản `v1` để sau này đổi API không làm hỏng ứng dụng cũ)"],
  ["Định dạng", "JSON, tên trường camelCase, thời gian theo chuẩn ISO 8601 giờ UTC (vd `2026-12-21T03:46:49.015Z`)"],
  ["Xác thực ứng dụng", "Header `X-Api-Key: lh_live_...` (chỉ cho API gửi log)"],
  ["Xác thực người dùng", "Header `Authorization: Bearer <access token>`; access token sống 15 phút, refresh token 7 ngày (xoay vòng mỗi lần dùng)"],
  ["Phân quyền", "Viewer: đọc log, thống kê, live tail, đánh dấu cảnh báo đã xử lý. Admin: thêm mọi quyền sửa cấu hình"],
  ["Phân trang", "Keyset: mỗi trang trả `nextCursor`, gửi lại ở tham số `cursor` để lấy trang sau"],
  ["Lỗi", "ProblemDetails: `{ title, status, detail, errors: { tenTruong: [\"thông báo\"] } }`"],
  ["Tài liệu tương tác", "Chạy ở chế độ Development, mở `http://localhost:5080/scalar`"],
], [1.2, 4]));
add(H2("6.2. Danh sách endpoint"));
add(table(["Phương thức + đường dẫn", "Quyền", "Mô tả"], [
  ["`POST /logs`", "API key", "Gửi một mảng log"],
  ["`GET /ingestion/status`", "Admin", "Tình trạng hàng đợi và bộ ghi (đã nhận, đã ghi, lỗi)"],
  ["`GET /logs`", "Viewer", "Tìm log: app, env, minLevel, from, to, q, traceId, source, templateHash, limit, cursor"],
  ["`GET /logs/{id}`", "Viewer", "Chi tiết một log (kèm thuộc tính, stack trace)"],
  ["`GET /logs/stream`", "Viewer", "Live tail (SSE): app, env, minLevel, q"],
  ["`GET /stats/overview`", "Viewer", "Số liệu trang tổng quan: app, env, from, to"],
  ["`GET /apps`, `GET /apps/{id}`", "Viewer", "Danh sách và chi tiết ứng dụng"],
  ["`POST /apps`, `PUT /apps/{id}`", "Admin", "Thêm, sửa ứng dụng (tên, mô tả, thời hạn lưu, bật/tắt)"],
  ["`GET /apps/{id}/keys`", "Viewer", "Danh sách API key (chỉ phần đầu, không lộ key)"],
  ["`POST /apps/{id}/keys`", "Admin", "Tạo key mới, trả key gốc **một lần duy nhất**"],
  ["`DELETE /apps/{id}/keys/{keyId}`", "Admin", "Thu hồi key"],
  ["`GET /alert-rules`, `GET /alert-rules/{id}`", "Viewer", "Luật cảnh báo"],
  ["`POST`, `PUT /{id}`, `DELETE /{id}` trên `/alert-rules`", "Admin", "Thêm, sửa, xóa luật"],
  ["`POST /alert-rules/test`", "Admin", "Gửi tin Telegram thử tới một chat"],
  ["`GET /alerts`", "Viewer", "Lịch sử cảnh báo: status (open/acknowledged), before, limit"],
  ["`GET /alerts/summary`", "Viewer", "Số cảnh báo đang mở (hiện trên menu)"],
  ["`POST /alerts/{id}/ack`, `POST /alerts/ack-all`", "Viewer", "Đánh dấu đã xử lý"],
  ["`GET /alerting/telegram`", "Admin", "Bot đã cấu hình chưa, tên bot"],
  ["`GET /alerting/telegram/chats`", "Admin", "Các chat vừa nhắn cho bot (để chọn chat id)"],
  ["`GET /users`, `POST /users`, `PUT /users/{id}`", "Admin", "Quản lý người dùng"],
  ["`POST /users/{id}/reset-password`", "Admin", "Đặt lại mật khẩu cho người khác"],
  ["`POST /auth/login`, `/auth/refresh`, `/auth/logout`", "Ai cũng gọi được", "Đăng nhập, làm mới phiên, đăng xuất (giới hạn 10 lần/phút/IP)"],
  ["`GET /auth/me`", "Viewer", "Thông tin người đang đăng nhập"],
  ["`POST /auth/change-password`", "Viewer", "Tự đổi mật khẩu, trả phiên mới"],
  ["`GET /health`", "Ai cũng gọi được", "Kiểm tra API và MongoDB còn sống"],
], [2.6, 1, 2.8]));
add(P("Các đường dẫn ở bảng trên đều nằm sau `/api/v1`, trừ `/health`."));
add(H2("6.3. Ví dụ: gửi log"));
add(code(`POST /api/v1/logs
X-Api-Key: lh_live_xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx
Content-Type: application/json

[
  {
    "timestamp": "2026-12-21T03:46:49Z",
    "level": "Error",
    "messageTemplate": "Không lưu được hóa đơn {InvoiceNo}",
    "message": "Không lưu được hóa đơn HD000123",
    "exception": "System.InvalidOperationException: Hết hàng\\n   at Shop.Sell()",
    "traceId": "4bf92f3577b34da6",
    "properties": { "InvoiceNo": "HD000123", "SourceContext": "Shop.Sales", "MachineName": "CUAHANG-01" }
  }
]

→ 202 Accepted
{ "accepted": 1, "rejected": 0, "errors": [] }`));
add(P("Chỉ `message` (hoặc `messageTemplate`) là bắt buộc. Thiếu `level` thì coi là Information, thiếu `timestamp` thì lấy giờ LogHub nhận."));
add(H2("6.4. Ví dụ: tìm log"));
add(code(`GET /api/v1/logs?app=hardwarehub&minLevel=Error&q=hóa đơn&limit=100
Authorization: Bearer eyJhbGciOi...

→ 200 OK
{
  "items": [
    { "id": "6b28a129907bdab19c0a6c5e", "timestamp": "2026-12-21T03:46:49.015Z",
      "app": "hardwarehub", "env": "production", "level": 4, "levelName": "Error",
      "message": "Không lưu được hóa đơn HD000123", "sourceContext": "Shop.Sales",
      "exceptionType": "System.InvalidOperationException", "traceId": "4bf92f3577b34da6" }
  ],
  "nextCursor": "AAAAAOH4..."   // gửi lại ở ?cursor= để lấy trang sau
}`));
add(H2("6.5. Ví dụ: live tail (SSE)"));
add(code(`GET /api/v1/logs/stream?app=hardwarehub&minLevel=Warning
Accept: text/event-stream

event: ready
data: {"connectedAt":"2026-12-21T03:46:47Z"}

event: logs
data: [{"id":"...","level":4,"message":"Hết hàng trong kho 12", ...}]

event: ping
data: {"at":"2026-12-21T03:47:02Z"}`));

// ============================================================ 7. FRONTEND
add(H1("7. Frontend (Dashboard Next.js)"));
add(H2("7.1. Tổng quan"));
add(P("Dashboard là một ứng dụng **Next.js 16** dùng App Router, viết bằng TypeScript. Các trang là React Client Component (chạy trên trình duyệt) vì cần tương tác nhiều; phần chạy trên server của Next.js đóng vai trò **BFF**: giữ token, gọi API, chặn trang khi chưa đăng nhập."));
add(table(["Đường dẫn trang", "Tệp chính", "Nội dung"], [
  ["`/login`", "`app/login/login-form.tsx`", "Đăng nhập"],
  ["`/overview`", "`app/(dashboard)/overview/overview.tsx`", "Tổng quan, biểu đồ"],
  ["`/logs`", "`app/(dashboard)/logs/log-explorer.tsx`, `log-detail.tsx`", "Tìm kiếm, chi tiết log"],
  ["`/live`", "`app/(dashboard)/live/live-tail.tsx`", "Live tail"],
  ["`/alerts`", "`app/(dashboard)/alerts/alerts-view.tsx`, `rule-list.tsx`", "Lịch sử cảnh báo, luật"],
  ["`/apps`, `/apps/[id]`", "`app/(dashboard)/apps/*`", "Ứng dụng, API key, thời hạn lưu"],
  ["`/users`", "`app/(dashboard)/users/user-list.tsx`", "Người dùng (chỉ Quản trị)"],
], [1.2, 3, 1.8]));
add(H2("7.2. Một yêu cầu đi từ giao diện tới CSDL"));
add(image(IMG + "diagram-request.png", "Hình 7.1. Đường đi của một yêu cầu tìm log"));
add(H2("7.3. Đăng nhập và giữ phiên"));
add(steps([
  "Người dùng nhập tài khoản ở `/login`. Form gửi tới route `app/api/auth/login/route.ts` (chạy trên server Next.js).",
  "Route gọi `POST /api/v1/auth/login` của API, nhận access token (15 phút) và refresh token (7 ngày).",
  "Next.js lưu hai token vào cookie `lh_at`, `lh_rt` với cờ **httpOnly** (JavaScript không đọc được), **SameSite=Lax**, **Secure** khi chạy HTTPS.",
  "Mỗi yêu cầu sau đó đi qua BFF `app/api/backend/[...path]/route.ts`. Hàm `callBackend` gắn access token. API trả 401 (token hết hạn) thì BFF tự đổi refresh token lấy cặp token mới rồi gọi lại, người dùng không hề biết.",
  "Refresh token chỉ dùng được một lần (xoay vòng). Nếu một token đã dùng bị gửi lại (dấu hiệu bị đánh cắp), API thu hồi mọi phiên của người dùng đó.",
  "`proxy.ts` (tên mới của middleware trong Next.js 16) chuyển hướng về `/login` khi không có cookie phiên.",
]));
add(H2("7.4. Gọi dữ liệu"));
add(bullets([
  "Mọi lời gọi API đi qua hàm `api()` trong `lib/api.ts`: tự thêm tiền tố `/api/backend`, tự đổi lỗi thành `ApiError` có danh sách lỗi theo trường.",
  "**TanStack Query** lo việc cache, trạng thái đang tải, tự làm mới (tổng quan mỗi phút, cảnh báo mỗi 15 giây), phân trang vô hạn (`useInfiniteQuery`) ở trang tìm kiếm.",
  "Lỗi 401 ở bất kỳ đâu được bắt tập trung trong `components/providers.tsx` và chuyển về trang đăng nhập.",
  "Live tail dùng `EventSource` của trình duyệt, tự kết nối lại sau 3 giây khi mất mạng, giữ tối đa 1.000 dòng để trang không bị nặng.",
  "Bộ lọc của trang Tìm kiếm và Tổng quan nằm trên URL (`?app=...&minLevel=...`), nên bấm Back/Forward hay gửi link đều giữ nguyên bộ lọc.",
]));
add(H2("7.5. Giao diện"));
add(bullets([
  "Tailwind CSS 4, bộ thành phần tự viết nhỏ gọn trong `components/ui`: Button, Input, Select, Field, Dialog (dùng thẻ `<dialog>` gốc của trình duyệt), Badge, Spinner.",
  "Biểu đồ số log là SVG tự vẽ (`components/level-chart.tsx`), không cần thư viện biểu đồ: cột chồng theo 4 nhóm mức độ, rê chuột hiện số liệu.",
  "Màu mức độ nhất quán ở mọi nơi: xám (Debug), xanh dương (Information), vàng (Warning), đỏ (Error/Fatal); luôn kèm chữ viết tắt (DBG, INF, WRN, ERR, FTL) để người khó phân biệt màu vẫn đọc được.",
  "Form có thông báo lỗi ngay dưới từng ô, nút bị khóa trong lúc đang gửi để tránh bấm hai lần.",
]));

// ============================================================ 8. CSDL
add(H1("8. Thiết kế cơ sở dữ liệu"));
add(H2("8.1. Vì sao chọn MongoDB"));
add(bullets([
  "**Log không có cấu trúc cố định:** mỗi ứng dụng gửi các thuộc tính khác nhau (InvoiceNo, TxId, OrderId...). MongoDB lưu tài liệu dạng JSON nên không cần tạo cột trước.",
  "**TTL index:** MongoDB tự xóa log hết hạn, không cần viết job dọn dẹp.",
  "**Time-series collection:** lưu số đếm theo phút rất gọn, truy vấn biểu đồ nhanh.",
  "**Change Streams:** nền tảng cho live tail và cảnh báo theo thời gian thực.",
  "**Text index:** tìm theo nội dung log.",
]));
add(H2("8.2. Sơ đồ dữ liệu"));
add(image(IMG + "diagram-db.png", "Hình 8.1. Các collection và quan hệ"));
add(P("MongoDB không có khóa ngoại như SQL Server. Quan hệ được giữ bằng cách lưu `_id` của tài liệu kia (`api_keys.appId`, `alerts.ruleId`, `refresh_tokens.userId`). Riêng `logs` lưu **mã ứng dụng** (`app = \"hardwarehub\"`) thay vì `_id`, vì log được đọc rất nhiều và mã ngắn dễ lọc, dễ đọc, không cần tra bảng ứng dụng."));
add(H2("8.3. Collection logs"));
add(P("Collection quan trọng nhất, chứa mọi dòng log. Tên trường được đặt **ngắn** vì MongoDB lưu tên trường trong từng tài liệu: với hàng triệu log, `lvl` thay cho `level` tiết kiệm đáng kể dung lượng."));
add(table(["Trường", "Kiểu", "Ý nghĩa"], [
  ["`_id`", "ObjectId", "Mã log, tăng dần theo thời gian tạo"],
  ["`ts`", "Date", "Thời điểm sự kiện xảy ra (theo ứng dụng gửi)"],
  ["`recvAt`", "Date", "Thời điểm LogHub nhận"],
  ["`app`", "String", "Mã ứng dụng, vd `hardwarehub`"],
  ["`env`", "String", "Môi trường, lấy theo API key: production, staging, development"],
  ["`lvl`", "Int32", "Mức độ 0–5 (lưu số để lọc theo khoảng, vd `lvl >= 4`)"],
  ["`tpl`", "String?", "Message template, vd `Đã lưu hóa đơn {InvoiceNo}`"],
  ["`tplHash`", "String", "Mã băm 16 ký tự của template (hoặc của message đã thay số bằng #), dùng gom log cùng loại"],
  ["`msg`", "String", "Nội dung đã điền giá trị"],
  ["`ex`", "Object?", "Exception: `type`, `msg`, `stack`"],
  ["`src`", "String?", "Nguồn (SourceContext), vd `HardwareHub.Sales.InvoiceService`"],
  ["`host`", "String?", "Tên máy gửi log"],
  ["`traceId`, `spanId`", "String?", "Mã truy vết để nối các log của cùng một yêu cầu"],
  ["`props`", "Object?", "Mọi thuộc tính khác, giữ nguyên cấu trúc"],
  ["`expireAt`", "Date", "Thời điểm tự xóa = `ts` + số ngày lưu theo mức độ của ứng dụng"],
], [1.2, 0.9, 4]));
add(H3("Index của logs"));
add(P("Index được thiết kế theo quy tắc **ESR** (Equality → Sort → Range): trường so sánh bằng đứng trước, trường sắp xếp và khoảng thời gian đứng sau, để mỗi truy vấn phổ biến đều có index phù hợp."));
add(table(["Tên index", "Khóa", "Phục vụ truy vấn"], [
  ["`ix_app_env_ts`", "app, env, ts giảm, _id giảm", "Lọc theo ứng dụng và môi trường, mới nhất trước"],
  ["`ix_app_lvl_ts`", "app, lvl, ts giảm", "Lọc theo ứng dụng và mức độ (vd Error của hardwarehub)"],
  ["`ix_ts`", "ts giảm, _id giảm", "Xem mọi log mới nhất, phân trang keyset"],
  ["`ix_traceId`", "traceId (partial: chỉ log có traceId)", "Theo dõi một yêu cầu"],
  ["`ix_tplHash_ts`", "tplHash, ts giảm", "\"Các lần xảy ra cùng mẫu\""],
  ["`tx_msg`", "text: msg, ex.msg (ngôn ngữ none)", "Tìm theo nội dung. Ngôn ngữ `none` để không tách gốc từ kiểu tiếng Anh, hợp với tiếng Việt"],
  ["`ttl_expireAt`", "expireAt (TTL, hết hạn ngay khi tới giờ)", "Tự xóa log hết hạn"],
], [1.3, 2.2, 2.6]));
add(note("**Vì sao logs không dùng time-series collection?** Time-series collection của MongoDB không hỗ trợ Change Streams và text index, mà LogHub cần cả hai (live tail, cảnh báo, tìm theo nội dung). Vì vậy `logs` là collection thường có TTL, còn số đếm cho biểu đồ được tách sang `log_metrics` dạng time-series.", "warn"));
add(H2("8.4. Collection log_metrics (time-series)"));
add(table(["Trường", "Kiểu", "Ý nghĩa"], [
  ["`ts`", "Date", "Phút (timeField của time-series)"],
  ["`meta.app`, `meta.env`, `meta.lvl`", "String, String, Int32", "Nhóm (metaField)"],
  ["`count`", "Int32", "Số log trong phút đó"],
], [2, 1.4, 2.8]));
add(P("Tạo với `granularity: minutes`, tự xóa sau 90 ngày. Bộ ghi log cộng dồn số đếm sau mỗi lô. Trang Tổng quan chỉ cần gom vài nghìn điểm thay vì đếm hàng triệu log."));
add(H2("8.5. Các collection còn lại"));
add(table(["Collection", "Trường chính", "Index"], [
  ["`applications`", "slug, name, description, retention {debugDays, informationDays, warningDays}, isActive, createdAt", "unique `slug`"],
  ["`api_keys`", "appId, env, name, prefix (vài ký tự đầu để nhận ra), hash (SHA-256), createdAt, lastUsedAt, revokedAt", "unique `hash`, `appId`"],
  ["`users`", "username (chữ thường), displayName, passwordHash (PBKDF2), role (Admin/Viewer), isActive, createdAt, lastLoginAt", "unique `username`"],
  ["`refresh_tokens`", "userId, hash, createdAt, expiresAt, usedAt", "unique `hash`, `userId`, TTL `expiresAt`"],
  ["`alert_rules`", "name, enabled, app?, env?, minLevel, contains?, threshold, windowMinutes, cooldownMinutes, telegramChatId?, createdAt, updatedAt, lastFiredAt", "`name`"],
  ["`alerts`", "ruleId, ruleName, firedAt, app, env, minLevel, count, threshold, windowMinutes, sampleMessage, sampleLogId, sampleLevel, status, acknowledgedAt/By, telegramChatId, notification {status, attempts, nextAttemptAt, claimedAt, sentAt, lastError}, expireAt", "`firedAt`, `{status, firedAt}`, `{notification.status, notification.nextAttemptAt}`, TTL `expireAt` (180 ngày)"],
  ["`alerting_state`", "_id = \"evaluator\", token (resume token), savedAt", "—"],
], [1.2, 3.2, 1.8]));
add(H2("8.6. Thời hạn lưu log (retention)"));
add(P("Mỗi ứng dụng có ba con số: số ngày giữ log Debug (và Verbose), Information, Warning trở lên. Mặc định 3 / 30 / 90 ngày, sửa được trên màn hình Ứng dụng. Lúc nhận log, LogHub tính `expireAt = ts + số ngày` và lưu vào chính log đó; MongoDB tự xóa khi tới giờ. Đổi thời hạn chỉ áp dụng cho log nhận từ lúc đó trở đi, log cũ giữ thời hạn lúc được ghi."));
add(H2("8.7. Phân trang keyset"));
add(P("Thay vì `skip(10000).limit(100)` (càng về sau càng chậm vì MongoDB phải đếm bỏ 10.000 dòng), LogHub ghi nhớ dòng cuối của trang trước (`ts` và `_id`) và lấy tiếp các dòng \"cũ hơn\" nó. Con trỏ này được mã hóa base64url thành `nextCursor`. Nhờ index `{ts, _id}`, trang thứ 1.000 cũng nhanh như trang đầu."));

// ============================================================ 9. SINK & HARDWAREHUB
add(H1("9. Gửi log từ ứng dụng"));
add(H2("9.1. Gói LogHub.Serilog.Sink"));
add(P("Ứng dụng .NET dùng Serilog chỉ cần thêm gói `LogHub.Serilog.Sink` và một dòng cấu hình. Sink tự gom log thành lô (mặc định 500 log hoặc mỗi 2 giây), giữ tối đa 10.000 log trong bộ nhớ khi mạng chậm, tự gửi lại khi LogHub trả 429 hoặc lỗi 5xx (trong 10 phút), bỏ lô và ghi vào SelfLog khi bị 400/401 (vì gửi lại cũng vô ích)."));
add(code(`// Cấu hình bằng code
Log.Logger = new LoggerConfiguration()
    .WriteTo.LogHub("http://localhost:5080", "lh_live_xxx")
    .CreateLogger();

// Hoặc trong appsettings.json
"Serilog": {
  "Using": [ "LogHub.Serilog.Sink" ],
  "WriteTo": [ { "Name": "LogHub", "Args": { "serverUrl": "http://localhost:5080", "apiKey": "lh_live_xxx" } } ]
}`));
add(H2("9.2. Tích hợp HardwareHub"));
add(bullets([
  "HardwareHub (ứng dụng WinUI 3) đọc mục `LogHub` trong `appsettings.json`: `ServerUrl`, `ApiKey`, `MinimumLevel` (mặc định Information).",
  "Khi `ApiKey` trống, HardwareHub không gửi log đi và vẫn chạy bình thường, nên cửa hàng không bị ảnh hưởng nếu LogHub chưa chạy.",
  "Gói sink được đặt trong thư mục `nuget-local/` của repo HardwareHub (chưa đưa lên nuget.org).",
  "Repo HardwareHub đang để công khai, nên key được đặt bằng biến môi trường `LogHub__ApiKey`, không ghi vào file trong repo.",
]));
add(H2("9.3. Ứng dụng viết bằng ngôn ngữ khác"));
add(P("Bất kỳ ngôn ngữ nào gửi được HTTP đều dùng được LogHub, ví dụ Mini Bank viết bằng Java/Spring Boot:"));
add(code(`curl -X POST http://localhost:5080/api/v1/logs \\
  -H "X-Api-Key: lh_live_xxx" -H "Content-Type: application/json" \\
  -d '[{"level":"Error","message":"Giao dịch TX123 bị từ chối: số dư không đủ"}]'`));

// ============================================================ 10. CÀI ĐẶT
add(H1("10. Hướng dẫn cài đặt"));
add(H2("10.1. Yêu cầu"));
add(table(["Thành phần", "Cần cho", "Ghi chú"], [
  ["Windows 10/11, macOS hoặc Linux", "Mọi cách chạy", "RAM từ 4 GB"],
  ["Docker Desktop", "Chạy bằng Docker (khuyên dùng)", "Mở Docker Desktop, đợi \"Engine running\""],
  ["Git", "Tải mã nguồn", "git-scm.com"],
  [".NET SDK 10", "Chỉ khi chạy để phát triển", "dotnet.microsoft.com"],
  ["Node.js 20 trở lên", "Chỉ khi chạy để phát triển", "nodejs.org"],
], [1.8, 1.8, 2.4]));
add(H2("10.2. Cách 1: Chạy toàn bộ bằng Docker (khuyên dùng)"));
add(P("Mở **PowerShell** (bấm phím Windows, gõ PowerShell, Enter) và làm lần lượt:"));
add(H3("Bước 1. Tải mã nguồn"));
add(code(`cd D:\\Workspace\\Personal\\Coding
git clone https://github.com/khanglv19/log-hub.git LogHub
cd LogHub`));
add(H3("Bước 2. Tạo file cấu hình .env"));
add(code(`copy deploy\\.env.example deploy\\.env
notepad deploy\\.env`));
add(P("Điền các giá trị (file `.env` chỉ nằm trên máy, không đưa lên GitHub):"));
add(table(["Biến", "Bắt buộc", "Ý nghĩa"], [
  ["`LOGHUB_JWT_SIGNING_KEY`", "Có", "Chuỗi ngẫu nhiên từ 32 ký tự để ký token đăng nhập"],
  ["`LOGHUB_ADMIN_PASSWORD`", "Nên có", "Mật khẩu tài khoản `admin` lần chạy đầu. Để trống thì LogHub tự sinh và in trong log của container loghub-api"],
  ["`LOGHUB_TELEGRAM_BOT_TOKEN`", "Không", "Token bot Telegram để gửi cảnh báo (xem mục 11.7)"],
  ["`LOGHUB_DASHBOARD_URL`", "Không", "Địa chỉ dashboard, dùng cho link trong tin nhắn (mặc định http://localhost:3000)"],
  ["`LOGHUB_MONGO_URI`", "Chỉ với Atlas", "Chuỗi kết nối MongoDB Atlas"],
], [1.9, 0.8, 3.3]));
add(P("Tạo nhanh chuỗi ngẫu nhiên cho khóa JWT bằng PowerShell:"));
add(code(`-join ((48..57)+(65..90)+(97..122) | Get-Random -Count 48 | % {[char]$_})`));
add(H3("Bước 3. Chạy"));
add(code(`docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build`));
add(P("Lần đầu mất khoảng 3–5 phút để tải và build. Lệnh tạo ba container:"));
add(table(["Container", "Cổng", "Vai trò"], [
  ["`logsys-mongo`", "27017", "MongoDB 9.0, replica set `rs0` (tự khởi tạo lần đầu)"],
  ["`loghub-api`", "5080", "LogHub.Api; kiểm tra tại http://localhost:5080/health"],
  ["`loghub-web`", "3000", "Dashboard; mở http://localhost:3000"],
], [1.4, 0.8, 3.8]));
add(H3("Bước 4. Đăng nhập"));
add(P("Mở http://localhost:3000, đăng nhập tài khoản `admin` với mật khẩu đã đặt ở bước 2. Nên đổi mật khẩu ngay (góc dưới bên trái, **Đổi mật khẩu**)."));
add(H3("Các lệnh thường dùng"));
add(table(["Việc cần làm", "Lệnh (chạy trong thư mục LogHub)"], [
  ["Xem container đang chạy", "`docker ps`"],
  ["Xem log của API", "`docker logs -f loghub-api`"],
  ["Tắt LogHub (giữ dữ liệu)", "`docker compose -f deploy/docker-compose.yml down`"],
  ["Cập nhật phiên bản mới", "`git pull` rồi chạy lại lệnh ở Bước 3"],
  ["Sao lưu dữ liệu", "`docker exec logsys-mongo mongodump --db loghub --archive=/data/db/backup.archive`"],
  ["Xóa sạch dữ liệu (cẩn thận)", "`docker compose -f deploy/docker-compose.yml down -v`"],
], [2, 4]));
add(H2("10.3. Cách 2: Chạy để phát triển"));
add(code(`# 1. Chỉ chạy MongoDB trong Docker
docker compose -f deploy/docker-compose.yml up -d logsys-mongo

# 2. API (http://localhost:5080, tài liệu API: http://localhost:5080/scalar)
dotnet run --project src/LogHub.Api

# 3. Dashboard (http://localhost:3000), mở cửa sổ PowerShell khác
cd web
npm install
npm run dev`));
add(P("Ở chế độ phát triển, nếu chưa đặt khóa JWT thì API tự sinh khóa tạm (khởi động lại phải đăng nhập lại). Mật khẩu admin tự sinh được in ra console lần chạy đầu, hoặc đặt trước bằng biến `Seed__AdminPassword`."));
add(H2("10.4. Cách 3: Dùng MongoDB Atlas (demo online)"));
add(steps([
  "Đăng nhập cloud.mongodb.com, tạo cluster **Free**, chọn vùng Singapore.",
  "Database Access: tạo user quyền `readWrite` trên database `loghub`.",
  "Network Access: thêm IP của máy chạy LogHub.",
  "Connect → Drivers: lấy chuỗi `mongodb+srv://...`, điền vào `LOGHUB_MONGO_URI` trong `deploy/.env`.",
  "Chạy: `docker compose -f deploy/docker-compose.atlas.yml --env-file deploy/.env up -d --build`.",
]));
add(note("Atlas Free giới hạn 0,5 GB dữ liệu và 100 thao tác mỗi giây. File compose cho Atlas đã đặt sẵn ghi theo lô thưa hơn và giới hạn 500 log/giây mỗi key. Nên đặt thời hạn lưu ngắn cho bản demo (vd 1 / 3 / 7 ngày). Chi tiết trong `docs/deploy-atlas.md`.", "warn"));
add(H2("10.5. Gỡ lỗi thường gặp"));
add(table(["Hiện tượng", "Nguyên nhân", "Cách xử lý"], [
  ["`container name \"/logsys-mongo\" is already in use`", "Còn container cũ cùng tên", "`docker rm -f logsys-mongo` rồi chạy lại"],
  ["Lệnh compose báo thiếu `LOGHUB_JWT_SIGNING_KEY`", "Chưa tạo hoặc chưa điền `deploy/.env`", "Làm lại Bước 2"],
  ["Trang web không mở được", "Container web chưa chạy xong hoặc Docker Desktop chưa bật", "`docker ps`, `docker logs loghub-web`"],
  ["Đăng nhập báo sai mật khẩu", "Mật khẩu admin chỉ được đặt ở lần chạy đầu", "Dùng mật khẩu lần đầu; quên thì xóa dữ liệu (`down -v`) hoặc nhờ admin khác đặt lại"],
  ["Ứng dụng gửi log bị 401", "Key sai, bị thu hồi, hoặc ứng dụng đang tắt nhận log", "Tạo key mới ở màn hình Ứng dụng"],
  ["Ứng dụng gửi log bị 429", "Vượt giới hạn tốc độ hoặc hàng đợi đầy", "Sink tự gửi lại; nếu thường xuyên thì tăng `Ingestion__LogsPerSecondPerKey`"],
  ["Cảnh báo ghi \"Chỉ hiện trên dashboard\"", "Chưa cấu hình bot hoặc luật chưa có chat Telegram", "Xem mục 11.7"],
], [2, 2, 2.2]));

// ============================================================ 11. SỬ DỤNG
add(H1("11. Hướng dẫn sử dụng"));
add(H2("11.1. Đăng nhập"));
add(image(IMG + "login.png", "Hình 11.1. Màn hình đăng nhập", 480));
add(P("Nhập tên đăng nhập và mật khẩu. Sai quá 10 lần trong một phút thì phải đợi một phút (chống dò mật khẩu). Phiên đăng nhập kéo dài 7 ngày nếu vẫn dùng thường xuyên."));
add(H2("11.2. Trang Tổng quan"));
add(image(IMG + "overview.png", "Hình 11.2. Trang Tổng quan"));
add(bullets([
  "**Bộ lọc** trên cùng: ứng dụng, môi trường, khoảng thời gian (1 giờ tới 30 ngày).",
  "**Bốn ô số**: tổng số log, số Warning, số Error và Fatal, số ứng dụng có log. Bấm ô Warning hoặc Error để mở trang Tìm kiếm đã lọc sẵn.",
  "**Biểu đồ**: mỗi cột là một khoảng thời gian (ghi ở góc phải, vd \"Mỗi cột 30 phút\"), các màu chồng lên nhau theo mức độ. Rê chuột lên cột để xem số liệu.",
  "**Theo ứng dụng**: ứng dụng nào nhiều lỗi nhất xếp trên cùng.",
  "**Lỗi lặp lại nhiều nhất**: gom các lỗi cùng mẫu, kèm số lần. Bấm vào để xem tất cả các lần xảy ra.",
]));
add(H2("11.3. Tìm kiếm log"));
add(image(IMG + "explorer.png", "Hình 11.3. Tìm kiếm log và xem chi tiết"));
add(steps([
  "Chọn ứng dụng, môi trường, mức độ, khoảng thời gian. Kết quả cập nhật ngay.",
  "Gõ chữ cần tìm vào ô tìm kiếm rồi nhấn **Enter** (tìm theo từ trong nội dung log và nội dung exception).",
  "Bấm một dòng để mở **Chi tiết log** bên phải: thời gian, nguồn, máy, mẫu log, exception (stack trace), các thuộc tính.",
  "Trong chi tiết: **Các lần xảy ra cùng mẫu** lọc mọi log cùng loại; **Xem cùng traceId** lọc các log của cùng một yêu cầu; **Sao chép JSON** để gửi cho đồng nghiệp.",
  "Cuộn xuống cuối bảng để tải thêm. Bấm **Làm mới** để lấy log mới nhất.",
  "Copy địa chỉ trên thanh trình duyệt để gửi đúng kết quả lọc cho người khác.",
]));
add(H2("11.4. Live tail"));
add(image(IMG + "live.png", "Hình 11.4. Live tail"));
add(bullets([
  "Log mới hiện ở **trên cùng** ngay khi ứng dụng gửi tới, dòng mới sáng lên rồi nhạt dần.",
  "Chấm xanh **Đang nhận log** cho biết kết nối ổn. Chấm vàng là đang kết nối lại.",
  "**Tạm dừng** để đọc kỹ: log mới vẫn được giữ lại, nút đổi thành **Tiếp tục (N log mới)**.",
  "**Xóa màn hình** để bắt đầu theo dõi từ đầu.",
  "Dùng khi thử tính năng mới: mở HardwareHub, bán thử một hóa đơn và xem log hiện ra.",
]));
add(H2("11.5. Ứng dụng và API key"));
add(image(IMG + "apps.png", "Hình 11.5. Danh sách ứng dụng"));
add(steps([
  "Bấm **Thêm ứng dụng**, nhập mã (chữ thường, số, gạch ngang, vd `hardwarehub`), tên, mô tả, thời hạn lưu log. Mã không đổi được sau khi tạo.",
  "Mở ứng dụng, bấm **Tạo key**. Đặt tên key để nhớ dùng ở đâu (vd \"Máy tính cửa hàng\") và chọn môi trường.",
  "Hộp thoại hiện key và đoạn cấu hình mẫu. **Sao chép ngay**: đây là lần duy nhất key được hiển thị, LogHub chỉ lưu bản băm.",
  "Key bị lộ hoặc không dùng nữa: bấm **Thu hồi**. Ứng dụng dùng key đó bị từ chối trong tối đa 5 phút.",
  "Bỏ chọn **Đang nhận log** để tạm ngưng nhận log của cả ứng dụng.",
]));
add(image(IMG + "key-created.png", "Hình 11.6. Key mới tạo chỉ hiện một lần"));
add(H2("11.6. Cảnh báo"));
add(H3("Tạo luật cảnh báo"));
add(image(IMG + "rule-dialog.png", "Hình 11.7. Thêm hoặc sửa luật cảnh báo"));
add(table(["Ô nhập", "Ý nghĩa", "Ví dụ"], [
  ["Tên luật", "Hiện ở đầu tin nhắn Telegram", "Lỗi ở cửa hàng"],
  ["Ứng dụng, Môi trường", "Để trống là áp dụng cho tất cả", "hardwarehub, production"],
  ["Mức độ từ", "Chỉ đếm log từ mức này trở lên", "Error trở lên"],
  ["Nội dung chứa", "Chỉ đếm log có chữ này (không phân biệt hoa thường)", "SQL"],
  ["Số log tối thiểu + Trong bao nhiêu phút", "Đủ N log trong M phút thì báo. N = 1 nghĩa là báo ngay khi có một log", "5 log trong 10 phút"],
  ["Im lặng sau khi báo", "Sau một lần báo, bỏ qua bao nhiêu phút để không nhắn liên tục khi lỗi kéo dài", "30 phút"],
  ["Chat Telegram", "Nơi nhận tin. Để trống thì chỉ ghi lịch sử trên dashboard", "123456789"],
], [1.7, 3, 1.5]));
add(P("Dòng mô tả ở cuối hộp thoại đọc lại luật bằng câu dễ hiểu, ví dụ \"Từ 5 log Error trở lên trong 10 phút ở mini-bank / production\", để kiểm tra trước khi lưu."));
add(H3("Lịch sử cảnh báo"));
add(image(IMG + "alerts.png", "Hình 11.8. Lịch sử cảnh báo"));
add(bullets([
  "Mỗi thẻ là một lần cảnh báo: luật nào, ứng dụng nào, bao nhiêu log, lúc nào, nội dung log mẫu.",
  "Dòng nhỏ cuối thẻ cho biết đã nhắn Telegram chưa, hoặc vì sao chưa nhắn được.",
  "**Xem log** mở trang Tìm kiếm đã lọc đúng ứng dụng và mức độ. **Đã xử lý** để đóng cảnh báo sau khi sửa xong; con số đỏ trên menu giảm theo.",
  "Bật tắt luật nhanh bằng công tắc ở tab **Luật cảnh báo**. Tắt thay vì xóa nếu chỉ muốn tạm ngưng.",
]));
add(image(IMG + "alert-rules.png", "Hình 11.9. Danh sách luật cảnh báo"));
add(H2("11.7. Cài đặt Telegram để nhận cảnh báo"));
add(steps([
  "Mở Telegram, tìm **@BotFather**, gửi lệnh `/newbot`, đặt tên và username cho bot (username phải kết thúc bằng `bot`).",
  "BotFather trả về **token** dạng `123456789:AAH...`. Giữ bí mật token này.",
  "Điền token vào dòng `LOGHUB_TELEGRAM_BOT_TOKEN` trong `deploy/.env`, rồi chạy lại lệnh `docker compose ... up -d --build`.",
  "Vào trang **Cảnh báo → Luật cảnh báo**: khung xanh \"Bot Telegram @ten_bot đã kết nối\" nghĩa là đã xong.",
  "Mở Telegram, tìm bot vừa tạo, bấm **Start** (gửi `/start`). Muốn cả nhóm nhận tin thì thêm bot vào nhóm và nhắn một câu bất kỳ.",
  "Trong hộp thoại luật, bấm **Tìm** để LogHub liệt kê các chat vừa nhắn cho bot, chọn chat của bạn.",
  "Bấm **Thử**: Telegram nhận được tin \"LogHub: tin thử...\" là thành công. Bấm **Lưu luật**.",
]));
add(H2("11.8. Người dùng và mật khẩu"));
add(image(IMG + "users.png", "Hình 11.10. Quản lý người dùng"));
add(table(["Vai trò", "Được làm"], [
  ["Quản trị (Admin)", "Mọi việc: thêm ứng dụng, tạo và thu hồi key, sửa thời hạn lưu, tạo luật cảnh báo, quản lý người dùng"],
  ["Chỉ xem (Viewer)", "Xem tổng quan, tìm log, live tail, xem cảnh báo và đánh dấu đã xử lý (người trực lỗi thường là người xử lý)"],
], [1.2, 4]));
add(bullets([
  "**Thêm người dùng**: tên đăng nhập, tên hiển thị, vai trò, mật khẩu ban đầu.",
  "**Sửa** (biểu tượng bút): đổi tên, vai trò, khóa tài khoản. Tài khoản bị khóa bị đăng xuất trong tối đa 15 phút.",
  "**Đặt lại mật khẩu** (biểu tượng chìa khóa) khi người dùng quên mật khẩu.",
  "Không ai tự khóa hay tự bỏ quyền Quản trị của chính mình được, để luôn còn ít nhất một người quản trị.",
  "Mỗi người tự đổi mật khẩu ở góc dưới bên trái. Đổi xong, các máy khác đang đăng nhập tài khoản đó bị đăng xuất.",
]));

// ============================================================ 12. BẢO MẬT
add(H1("12. Bảo mật"));
add(table(["Mối nguy", "LogHub xử lý thế nào"], [
  ["Lộ API key trong CSDL", "Chỉ lưu SHA-256 của key; key gốc hiện một lần lúc tạo. Thu hồi được bất cứ lúc nào."],
  ["Lộ mật khẩu người dùng", "Băm bằng PBKDF2 (PasswordHasher của ASP.NET Core Identity), có salt, tự nâng cấp khi thuật toán đổi."],
  ["Đánh cắp token qua JavaScript độc hại (XSS)", "Token nằm trong cookie httpOnly do server Next.js đọc; trình duyệt không bao giờ thấy token."],
  ["Đánh cắp refresh token", "Refresh token xoay vòng, lưu dạng băm, có hạn. Token cũ bị dùng lại: thu hồi mọi phiên của người đó."],
  ["Dò mật khẩu", "Giới hạn 10 lần đăng nhập mỗi phút mỗi IP."],
  ["Một ứng dụng gửi log ồ ạt làm sập hệ thống", "Giới hạn tốc độ theo key, giới hạn kích thước request, hàng đợi có sức chứa, từ chối cả lô khi đầy."],
  ["Lộ bí mật trên GitHub (repo công khai)", "Khóa JWT, mật khẩu admin, token Telegram, chuỗi Atlas chỉ đọc từ biến môi trường; `.env` nằm trong .gitignore. Production thiếu khóa JWT thì API từ chối khởi động."],
  ["Token Telegram lọt vào log", "Token nằm trong URL của Bot API nên HttpClient gửi Telegram đã tắt hẳn log; thông báo lỗi không chứa URL."],
  ["Chèn mã HTML qua nội dung log vào tin Telegram", "Mọi nội dung từ log được escape trước khi đưa vào tin nhắn HTML."],
  ["Mở trang chuyển hướng tới web lạ sau đăng nhập", "Tham số `next` ở trang đăng nhập chỉ chấp nhận đường dẫn nội bộ."],
  ["Người chỉ xem sửa cấu hình", "Mọi endpoint ghi đều yêu cầu quyền Admin, kiểm tra ở API (không chỉ ẩn nút trên giao diện)."],
], [2, 4]));

// ============================================================ 13. KIỂM THỬ
add(H1("13. Kiểm thử và chất lượng"));
add(H2("13.1. Các loại test"));
add(table(["Loại", "Số test", "Kiểm tra gì"], [
  ["Unit test", "~50", "Chuẩn hóa log, hàng đợi, con trỏ phân trang, sinh API key, Serilog sink, so khớp luật, cửa sổ trượt, soạn tin Telegram, kiểm tra dữ liệu luật"],
  ["Test kiến trúc (NetArchTest)", "6", "Module không phụ thuộc module khác; Shared không phụ thuộc module nào"],
  ["Integration test (Testcontainers)", "17", "Chạy LogHub.Api thật với MongoDB 9.0 thật trong Docker: gửi và tìm log, phân trang, thu hồi key, đăng nhập và xoay refresh token, thống kê, live tail SSE, cảnh báo (với Telegram giả), quyền người dùng, đổi mật khẩu"],
], [1.6, 0.7, 4]));
add(P("Tổng cộng 75 test, chạy bằng một lệnh `dotnet test` (cần Docker cho integration test)."));
add(H2("13.2. CI trên GitHub Actions"));
add(P("Mỗi lần đẩy code lên GitHub, ba nhóm việc tự chạy: (1) build .NET, chạy unit test, test kiến trúc, integration test, đóng gói sink; (2) dashboard: lint, kiểm tra kiểu TypeScript, build; (3) build hai Docker image. Mọi commit của 4 giai đoạn đều qua CI."));
add(H2("13.3. Kiểm thử tải"));
add(P("Công cụ `tools/LogHub.LoadTest` gửi log giả lập (có template, thuộc tính, traceId) bằng nhiều luồng song song, gặp 429 thì đợi đúng `Retry-After` rồi gửi lại như sink thật."));
add(table(["Lần chạy", "Số log", "Thời gian", "Thông lượng", "Độ trễ p50 / p95 / p99"], [
  ["500 log/lần, 8 luồng", "200.000", "7,5 giây", "~26.500 log/giây", "35 / 98 / 262 ms"],
  ["1.000 log/lần, 8 luồng", "1.000.000", "54,8 giây", "~18.200 log/giây", "21 / 105 / 166 ms"],
], [1.6, 1, 1, 1.3, 1.6]));
add(P("Máy thử: 4 vCPU, 16 GB RAM, MongoDB trong Docker cùng máy. Sau mỗi lần chạy, số log trong MongoDB khớp đúng số đã gửi: **không mất log nào**. Một số lần 429 là cơ chế chống quá tải hoạt động đúng khi hàng đợi đầy."));
add(table(["Truy vấn khi đã có 1,2 triệu log", "Thời gian"], [
  ["100 log mới nhất", "2 ms"],
  ["Lọc ứng dụng + mức Error", "15 ms"],
  ["Tìm theo nội dung", "3 ms"],
  ["Trang Tổng quan 24 giờ", "~0,5 giây"],
], [4, 2]));

// ============================================================ 14. HẠN CHẾ
add(H1("14. Hạn chế và hướng phát triển"));
add(H2("14.1. Hạn chế hiện tại"));
add(bullets([
  "Hàng đợi nằm trong bộ nhớ: nếu máy chủ mất điện đột ngột, các log vừa nhận nhưng chưa kịp ghi (tối đa khoảng 1 giây) có thể mất. Tắt máy bình thường thì không mất.",
  "Cửa sổ đếm cảnh báo nằm trong bộ nhớ: khởi động lại thì bộ đếm của lần cảnh báo đang dở về 0 (log không bị sót, chỉ đếm lại).",
  "Giới hạn tốc độ và cache API key tính theo từng tiến trình; chạy nhiều máy chủ API thì mỗi máy có giới hạn riêng.",
  "Text index chiếm nhiều dung lượng (khoảng 600 MB index cho 1,2 triệu log).",
  "Telegram mới được kiểm thử bằng bot giả trong môi trường tự động; cần thử với bot thật khi cài đặt.",
  "Chưa phân quyền theo từng ứng dụng (người xem thấy log của mọi ứng dụng).",
]));
add(H2("14.2. Hướng phát triển"));
add(bullets([
  "Thêm kênh cảnh báo: email, Slack, Discord, webhook.",
  "Phân quyền theo ứng dụng, đăng nhập bằng Google/Microsoft.",
  "Hàng đợi bền vững (vd Redis Streams, Kafka) khi cần chạy nhiều máy chủ và không được mất log nào.",
  "Đưa `LogHub.Serilog.Sink` lên nuget.org để ai cũng cài được.",
  "Thêm sink cho Java (Logback) để Mini Bank gửi log dễ hơn.",
  "Dashboard tùy biến: người dùng tự thêm biểu đồ theo thuộc tính (vd số hóa đơn theo giờ).",
  "Dùng Atlas Search thay cho text index khi lên Atlas bản trả phí.",
]));

// ============================================================ PHỤ LỤC
add(H1("Phụ lục A. Biến cấu hình của LogHub.Api"));
add(table(["Biến môi trường", "Mặc định", "Ý nghĩa"], [
  ["`Mongo__ConnectionString`", "mongodb://localhost:27017/?replicaSet=rs0&directConnection=true", "Chuỗi kết nối MongoDB"],
  ["`Mongo__Database`", "loghub", "Tên database"],
  ["`Jwt__SigningKey`", "(trống)", "Khóa ký JWT, từ 32 ký tự. Bắt buộc khi chạy production"],
  ["`Jwt__AccessTokenMinutes`", "15", "Thời gian sống của access token"],
  ["`Jwt__RefreshTokenDays`", "7", "Thời gian sống của refresh token"],
  ["`Seed__AdminUsername`", "admin", "Tên tài khoản quản trị tạo lần đầu"],
  ["`Seed__AdminPassword`", "(trống = tự sinh)", "Mật khẩu tài khoản quản trị lần đầu"],
  ["`Ingestion__QueueCapacity`", "100000", "Sức chứa hàng đợi (số log)"],
  ["`Ingestion__BatchSize`", "1000", "Số log tối đa mỗi lần ghi"],
  ["`Ingestion__FlushInterval`", "00:00:01", "Ghi ít nhất mỗi khoảng thời gian này"],
  ["`Ingestion__MaxEventsPerRequest`", "1000", "Số log tối đa mỗi request"],
  ["`Ingestion__MaxRequestBytes`", "1048576", "Kích thước request tối đa (1 MB)"],
  ["`Ingestion__LogsPerSecondPerKey`", "5000", "Giới hạn tốc độ mỗi key"],
  ["`Ingestion__BurstPerKey`", "10000", "Số log được gửi dồn một lúc"],
  ["`LiveTail__MaxConnections`", "50", "Số kết nối live tail cùng lúc"],
  ["`Alerting__DashboardUrl`", "http://localhost:3000", "Link trong tin nhắn cảnh báo"],
  ["`Alerting__TimeZone`", "Asia/Ho_Chi_Minh", "Múi giờ hiển thị trong tin nhắn"],
  ["`Alerting__MaxSendAttempts`", "5", "Số lần gửi Telegram tối đa"],
  ["`Alerting__HistoryDays`", "180", "Số ngày giữ lịch sử cảnh báo"],
  ["`Telegram__BotToken`", "(trống)", "Token bot Telegram"],
  ["`Cors__Origins__0`", "http://localhost:3000", "Địa chỉ dashboard được phép gọi API trực tiếp"],
], [2.2, 2, 2.2]));
add(P("Dashboard Next.js dùng hai biến: `LOGHUB_API_URL` (địa chỉ API, mặc định http://localhost:5080) và `LOGHUB_INSECURE_COOKIES` (đặt `true` khi chạy bằng http trên máy cá nhân)."));

add(H1("Phụ lục B. Câu hỏi thường gặp khi phỏng vấn"));
add(P("Một số câu hỏi nhà tuyển dụng hay hỏi về dự án dạng này, kèm ý trả lời ngắn để chuẩn bị."));
const qa = [
  ["Vì sao API trả 202 mà không đợi ghi xong?", "Ghi CSDL là phần chậm nhất. Trả 202 sau khi log đã vào hàng đợi giúp ứng dụng gửi không bị chậm theo LogHub; bộ ghi nền gom lô để ghi hiệu quả hơn nhiều so với ghi từng dòng. Đánh đổi là có thể mất tối đa khoảng 1 giây log nếu máy chủ mất điện đột ngột."],
  ["Làm sao không mất log khi hàng đợi đầy?", "Không nhận rồi làm rơi: hàng đợi đầy thì từ chối cả lô với 429 và Retry-After. Sink phía ứng dụng giữ log lại và gửi lại sau. Kiểm thử tải 1 triệu log xác nhận không mất dòng nào."],
  ["Vì sao chọn MongoDB thay vì SQL Server hay Elasticsearch?", "Log có thuộc tính không cố định nên hợp với tài liệu JSON; MongoDB có sẵn TTL, time-series, text index và Change Streams đủ cho mọi nhu cầu của LogHub trong một CSDL. Elasticsearch mạnh hơn về tìm kiếm toàn văn nhưng nặng và tốn tài nguyên hơn nhiều cho quy mô này."],
  ["Change Streams hoạt động thế nào, có gì cần lưu ý?", "MongoDB đọc oplog của replica set và đẩy các thay đổi khớp bộ lọc cho người nghe. Cần replica set (kể cả một node), nên lọc ngay trong pipeline để giảm dữ liệu, và lưu resume token để đọc tiếp sau khi khởi động lại."],
  ["Nếu chạy hai máy chủ LogHub thì cảnh báo có bị gửi hai lần không?", "Không. Việc \"kích hoạt\" cảnh báo dùng findOneAndUpdate có điều kiện trên lastFiredAt, và việc gửi dùng chuyển trạng thái Pending → Sending nguyên tử, nên chỉ một máy thắng."],
  ["Phân trang keyset khác skip/limit thế nào?", "skip phải đọc bỏ N dòng nên càng về sau càng chậm, và kết quả bị lệch khi có log mới chen vào. Keyset nhớ (ts, _id) của dòng cuối và lấy tiếp từ đó, dùng index nên luôn nhanh và ổn định."],
  ["Modular Monolith khác Microservices thế nào, khi nào nên tách?", "Một tiến trình, một lần triển khai, nhưng code chia module có ranh giới được test tự động. Nên tách khi một module cần mở rộng riêng (vd Ingestion nhận rất nhiều log) hoặc do nhóm khác phụ trách."],
  ["Vì sao dùng BFF và cookie httpOnly thay vì lưu token trong localStorage?", "localStorage đọc được bằng JavaScript, nếu trang bị chèn script độc hại thì token bị lấy mất. Cookie httpOnly không đọc được bằng JavaScript; BFF trên server Next.js mới là nơi dùng token."],
  ["Làm sao đảm bảo các module không phụ thuộc nhau theo thời gian?", "Test kiến trúc bằng NetArchTest chạy trong CI: module nào tham chiếu module khác thì build đỏ."],
];
qa.forEach(([q, a]) => {
  add(new Paragraph({ children: [new TextRun({ text: q, bold: true, font: FONT, color: "1E3A8A" })], spacing: { before: 160, after: 60 } }));
  add(P(a));
});

// ============================================================ DOCUMENT
const doc = new Document({
  creator: "Khang",
  title: "LogHub – Tài liệu dự án",
  description: "Tài liệu dự án LogHub: hệ thống log tập trung",
  features: { updateFields: true },
  styles: {
    default: { document: { run: { font: FONT, size: 22 } } },
    paragraphStyles: [
      { id: "Heading1", name: "Heading 1", basedOn: "Normal", next: "Normal", quickFormat: true, run: { font: FONT, size: 34, bold: true, color: "1E3A8A" }, paragraph: { spacing: { before: 120, after: 200 }, keepNext: true, outlineLevel: 0, border: { bottom: { style: BorderStyle.SINGLE, size: 8, color: "1E3A8A", space: 6 } } } },
      { id: "Heading2", name: "Heading 2", basedOn: "Normal", next: "Normal", quickFormat: true, run: { font: FONT, size: 27, bold: true, color: "0F172A" }, paragraph: { spacing: { before: 280, after: 120 }, keepNext: true, outlineLevel: 1 } },
      { id: "Heading3", name: "Heading 3", basedOn: "Normal", next: "Normal", quickFormat: true, run: { font: FONT, size: 23, bold: true, color: "334155" }, paragraph: { spacing: { before: 200, after: 80 }, keepNext: true, outlineLevel: 2 } },
    ],
  },
  numbering: { config: numberingConfig() },
  sections: [
    {
      properties: { page: { size: { width: 11906, height: 16838 }, margin: { top: 1440, bottom: 1440, left: 1440, right: 1440 } }, titlePage: true },
      headers: {
        default: new Header({ children: [new Paragraph({ alignment: AlignmentType.RIGHT, children: [new TextRun({ text: "LogHub – Tài liệu dự án", font: FONT, size: 18, color: "94A3B8" })] })] }),
        first: new Header({ children: [new Paragraph({ children: [] })] }),
      },
      footers: {
        default: new Footer({ children: [new Paragraph({ alignment: AlignmentType.CENTER, children: [new TextRun({ children: ["Trang ", PageNumber.CURRENT, " / ", PageNumber.TOTAL_PAGES], font: FONT, size: 18, color: "64748B" })] })] }),
        first: new Footer({ children: [new Paragraph({ children: [] })] }),
      },
      children: [...cover, ...c],
    },
  ],
});

Packer.toBuffer(doc).then((buf) => {
  fs.writeFileSync(process.argv[2] ?? require("path").join(__dirname, "..", "LogHub-tai-lieu-du-an.docx"), buf);
  console.log("written");
});
