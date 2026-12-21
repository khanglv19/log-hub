using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;

// Kiểm thử tải cho API nhận log của LogHub.
// Cách chạy:
//   dotnet run -c Release --project tools/LogHub.LoadTest -- --url http://localhost:5080 --key lh_test_xxx --total 200000 --batch 500 --concurrency 8

var options = Args.Parse(args);
if (options.Key is null)
{
    Console.Error.WriteLine("Thiếu --key (API key của một ứng dụng trong LogHub).");
    return 1;
}

using var http = new HttpClient { BaseAddress = new Uri(options.Url), Timeout = TimeSpan.FromSeconds(30) };
http.DefaultRequestHeaders.Add("X-Api-Key", options.Key);

var requests = (int)Math.Ceiling(options.Total / (double)options.Batch);
var latencies = new List<double>(requests);
var statuses = new Dictionary<HttpStatusCode, int>();
long accepted = 0;
var next = -1;
var gate = new object();

Console.WriteLine($"Gửi {options.Total:N0} log, {options.Batch} log/request, {options.Concurrency} luồng song song tới {options.Url}");
var total = Stopwatch.StartNew();

await Task.WhenAll(Enumerable.Range(0, options.Concurrency).Select(async worker =>
{
    var random = new Random(worker);
    while (true)
    {
        var i = Interlocked.Increment(ref next);
        if (i >= requests) return;

        var size = Math.Min(options.Batch, options.Total - i * options.Batch);
        var batch = Enumerable.Range(0, size).Select(n => MakeEvent(random, i * options.Batch + n)).ToArray();

        HttpStatusCode status;
        int ok = 0;
        double elapsed;
        while (true)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                using var response = await http.PostAsJsonAsync("/api/v1/logs", batch);
                status = response.StatusCode;
                elapsed = sw.Elapsed.TotalMilliseconds;
                if (status == HttpStatusCode.Accepted)
                    ok = (await response.Content.ReadFromJsonAsync<IngestResult>())?.Accepted ?? 0;
                else if (status == HttpStatusCode.TooManyRequests)
                {
                    // Tôn trọng Retry-After như sink thật: chờ rồi gửi lại đúng request này.
                    lock (gate) statuses[status] = statuses.GetValueOrDefault(status) + 1;
                    await Task.Delay(response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(1));
                    continue;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                status = 0;
                elapsed = sw.Elapsed.TotalMilliseconds;
            }
            break;
        }

        Interlocked.Add(ref accepted, ok);
        lock (gate)
        {
            if (status == HttpStatusCode.Accepted) latencies.Add(elapsed);
            statuses[status] = statuses.GetValueOrDefault(status) + 1;
        }
    }
}));

total.Stop();
latencies.Sort();
double P(double p) => latencies.Count == 0 ? 0 : latencies[Math.Min(latencies.Count - 1, (int)(p / 100 * latencies.Count))];

Console.WriteLine();
Console.WriteLine($"Thời gian:        {total.Elapsed.TotalSeconds:N1} giây");
Console.WriteLine($"Log được nhận:    {accepted:N0}");
Console.WriteLine($"Thông lượng:      {accepted / total.Elapsed.TotalSeconds:N0} log/giây");
Console.WriteLine($"Độ trễ request:   p50 {P(50):N1} ms · p95 {P(95):N1} ms · p99 {P(99):N1} ms · max {(latencies.Count > 0 ? latencies[^1] : 0):N1} ms");
Console.WriteLine($"Mã phản hồi:      {string.Join(", ", statuses.OrderBy(s => s.Key).Select(s => $"{(int)s.Key}×{s.Value:N0}"))}");
return 0;

static object MakeEvent(Random random, int n)
{
    var level = random.Next(100) switch
    {
        < 20 => "Debug",
        < 85 => "Information",
        < 95 => "Warning",
        < 99 => "Error",
        _ => "Fatal",
    };
    return new
    {
        timestamp = DateTime.UtcNow,
        level,
        messageTemplate = "Đơn hàng {OrderId} của khách {CustomerId} xử lý trong {Elapsed} ms",
        message = $"Đơn hàng HD{n:D7} của khách KH{random.Next(1000):D4} xử lý trong {random.Next(5, 900)} ms",
        properties = new Dictionary<string, object>
        {
            ["OrderId"] = $"HD{n:D7}",
            ["CustomerId"] = $"KH{random.Next(1000):D4}",
            ["Elapsed"] = random.Next(5, 900),
            ["SourceContext"] = "LoadTest.Orders",
            ["MachineName"] = "loadtest",
        },
        traceId = Guid.NewGuid().ToString("N"),
    };
}

internal sealed record IngestResult(int Accepted, int Rejected);

internal sealed record Args(string Url, string? Key, int Total, int Batch, int Concurrency)
{
    public static Args Parse(string[] args)
    {
        string Get(string name, string fallback)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }
        return new Args(
            Get("--url", "http://localhost:5080"),
            Get("--key", "") is { Length: > 0 } key ? key : null,
            int.Parse(Get("--total", "100000")),
            int.Parse(Get("--batch", "500")),
            int.Parse(Get("--concurrency", "8")));
    }
}
