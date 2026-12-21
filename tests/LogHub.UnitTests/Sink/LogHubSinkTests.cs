using System.Net;
using System.Text.Json;
using LogHub.Serilog.Sink;
using Serilog.Events;
using Serilog.Parsing;

namespace LogHub.UnitTests.Sink;

public class LogHubSinkTests
{
    private static LogEvent Event(string template, LogEventLevel level = LogEventLevel.Information, Exception? ex = null, params (string, object)[] props)
    {
        var parsed = new MessageTemplateParser().Parse(template);
        var properties = props.Select(p => new LogEventProperty(p.Item1, new ScalarValue(p.Item2)));
        return new LogEvent(new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.FromHours(7)), level, ex, parsed, properties);
    }

    [Fact]
    public void Formatter_writes_the_fields_loghub_expects()
    {
        Exception ex;
        try { throw new InvalidOperationException("Hết hàng"); } catch (Exception e) { ex = e; }

        var json = new LogHubJsonFormatter().FormatBatch([Event("Không lưu được hóa đơn {InvoiceNo}", LogEventLevel.Error, ex, ("InvoiceNo", "HD000123"))]);
        var item = JsonDocument.Parse(json).RootElement[0];

        Assert.Equal("Error", item.GetProperty("level").GetString());
        Assert.Equal("Không lưu được hóa đơn {InvoiceNo}", item.GetProperty("messageTemplate").GetString());
        Assert.Equal("Không lưu được hóa đơn \"HD000123\"", item.GetProperty("message").GetString());
        Assert.StartsWith("System.InvalidOperationException: Hết hàng", item.GetProperty("exception").GetString());
        Assert.Equal("HD000123", item.GetProperty("properties").GetProperty("InvoiceNo").GetString());
        Assert.Equal(DateTimeOffset.Parse("2026-12-21T02:00:00Z"), item.GetProperty("timestamp").GetDateTimeOffset());
    }

    [Fact]
    public async Task Sends_api_key_header_to_logs_endpoint()
    {
        var handler = new FakeHandler(HttpStatusCode.Accepted);
        using var sink = new LogHubSink("http://loghub.test/", "lh_live_key", handler: handler);

        await sink.EmitBatchAsync([Event("a"), Event("b")]);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("http://loghub.test/api/v1/logs", request.Uri);
        Assert.Equal("lh_live_key", request.ApiKey);
        Assert.Equal(2, JsonDocument.Parse(request.Body).RootElement.GetArrayLength());
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Transient_errors_throw_so_serilog_retries(HttpStatusCode status)
    {
        using var sink = new LogHubSink("http://loghub.test", "k", handler: new FakeHandler(status));
        await Assert.ThrowsAsync<LogHubUnavailableException>(() => sink.EmitBatchAsync([Event("a")]));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task Permanent_errors_drop_the_batch_without_throwing(HttpStatusCode status)
    {
        using var sink = new LogHubSink("http://loghub.test", "k", handler: new FakeHandler(status));
        await sink.EmitBatchAsync([Event("a")]);
    }

    [Fact]
    public void Large_batches_are_split_under_the_server_size_limit()
    {
        using var sink = new LogHubSink("http://loghub.test", "k", handler: new FakeHandler(HttpStatusCode.Accepted));
        var big = new string('x', 10_000);
        var batch = Enumerable.Range(0, 200).Select(_ => Event(big)).ToList();

        var payloads = sink.BuildPayloads(batch).ToList();

        Assert.True(payloads.Count > 1);
        Assert.All(payloads, p => Assert.True(System.Text.Encoding.UTF8.GetByteCount(p) <= LogHubSink.MaxPayloadBytes));
        Assert.Equal(200, payloads.Sum(p => JsonDocument.Parse(p).RootElement.GetArrayLength()));
    }

    private sealed class FakeHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public List<(string Uri, string? ApiKey, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            request.Headers.TryGetValues("X-Api-Key", out var keys);
            Requests.Add((request.RequestUri!.ToString(), keys?.FirstOrDefault(), body));
            return new HttpResponseMessage(status) { Content = new StringContent("{}") };
        }
    }
}
