// Ứng dụng mẫu: gửi vài log tới LogHub qua LogHub.Serilog.Sink.
// Chạy: dotnet run --project samples/LogHub.Sample -- http://localhost:5080 lh_live_xxx
using Serilog;
using Serilog.Debugging;

if (args.Length < 2)
{
    Console.WriteLine("Cách dùng: LogHub.Sample <serverUrl> <apiKey>");
    return 1;
}

SelfLog.Enable(Console.Error);

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Debug()
    .Enrich.WithProperty("MachineName", Environment.MachineName)
    .WriteTo.Console()
    .WriteTo.LogHub(args[0], args[1])
    .CreateLogger();

var log = Log.ForContext("SourceContext", "LogHub.Sample");
log.Information("Ứng dụng mẫu khởi động lúc {StartedAt}", DateTimeOffset.Now);
for (var i = 1; i <= 5; i++)
{
    log.Debug("Xử lý đơn {OrderNo}, bước {Step}", $"DH{i:000}", i);
}
log.Warning("Tồn kho {Product} còn {Quantity}", "Thép D10", 3);
try
{
    throw new InvalidOperationException("Không đủ hàng để xuất kho");
}
catch (Exception ex)
{
    log.Error(ex, "Không lưu được phiếu xuất {VoucherNo}", "PX000042");
}

// Đóng logger để sink gửi nốt lô cuối trước khi thoát.
await Log.CloseAndFlushAsync();
return 0;
