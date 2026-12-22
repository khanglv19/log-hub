# LogHub.Serilog.Sink

Serilog sink gửi log theo lô tới [LogHub](https://github.com/khanglv19/log-hub).

```csharp
Log.Logger = new LoggerConfiguration()
    .WriteTo.LogHub("http://localhost:5080", "lh_live_xxx")
    .CreateLogger();
```

Hoặc trong `appsettings.json` (Serilog.Settings.Configuration):

```json
"Serilog": {
  "Using": [ "LogHub.Serilog.Sink" ],
  "WriteTo": [
    { "Name": "LogHub", "Args": { "serverUrl": "http://localhost:5080", "apiKey": "lh_live_xxx" } }
  ]
}
```

| Tham số | Mặc định | Ý nghĩa |
| --- | --- | --- |
| `batchSizeLimit` | 500 | Số log mỗi lần gửi (tối đa 1.000) |
| `period` | 2 giây | Chu kỳ gửi |
| `queueLimit` | 10.000 | Số log giữ trong bộ nhớ khi LogHub không chạy; quá mức thì bỏ log mới nhất |
| `restrictedToMinimumLevel` | Verbose | Mức tối thiểu gửi đi |

Khi LogHub trả 429 hoặc lỗi 5xx, lô được giữ lại và gửi lại tối đa 10 phút. Khi key sai (401) hoặc dữ liệu sai (400), lô bị bỏ và lý do được ghi vào `SelfLog`.
