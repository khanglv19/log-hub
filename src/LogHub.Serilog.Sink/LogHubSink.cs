using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Serilog.Core;
using Serilog.Debugging;
using Serilog.Events;

namespace LogHub.Serilog.Sink
{
    /// <summary>
    /// Sink gửi log theo lô tới LogHub. Việc gom lô, hàng đợi giới hạn và thử lại do cơ chế batching
    /// có sẵn của Serilog đảm nhận; sink này chỉ định dạng và gửi HTTP.
    /// </summary>
    public sealed class LogHubSink : IBatchedLogEventSink, IDisposable
    {
        /// <summary>Server từ chối request lớn hơn 1 MB, nên tách lô khi vượt ngưỡng này.</summary>
        internal const int MaxPayloadBytes = 900 * 1024;

        private readonly HttpClient _http;
        private readonly Uri _endpoint;
        private readonly LogHubJsonFormatter _formatter;

        public LogHubSink(string serverUrl, string apiKey, IFormatProvider? formatProvider = null, HttpMessageHandler? handler = null)
        {
            if (string.IsNullOrWhiteSpace(serverUrl)) throw new ArgumentException("Thiếu serverUrl của LogHub.", nameof(serverUrl));
            if (string.IsNullOrWhiteSpace(apiKey)) throw new ArgumentException("Thiếu apiKey của LogHub.", nameof(apiKey));

            _endpoint = new Uri(serverUrl.TrimEnd('/') + "/api/v1/logs");
            _formatter = new LogHubJsonFormatter(formatProvider);
            _http = handler == null ? new HttpClient() : new HttpClient(handler);
            _http.Timeout = TimeSpan.FromSeconds(10);
            _http.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
        }

        public async Task EmitBatchAsync(IReadOnlyCollection<LogEvent> batch)
        {
            foreach (var payload in BuildPayloads(batch))
            {
                await SendAsync(payload).ConfigureAwait(false);
            }
        }

        public Task OnEmptyBatchAsync() => Task.CompletedTask;

        /// <summary>Tách lô thành nhiều payload, mỗi payload dưới MaxPayloadBytes.</summary>
        internal IEnumerable<string> BuildPayloads(IReadOnlyCollection<LogEvent> batch)
        {
            var payload = _formatter.FormatBatch(batch);
            if (Encoding.UTF8.GetByteCount(payload) <= MaxPayloadBytes || batch.Count == 1)
            {
                yield return payload;
                yield break;
            }

            var half = batch.Count / 2;
            foreach (var p in BuildPayloads(batch.Take(half).ToList()))
                yield return p;
            foreach (var p in BuildPayloads(batch.Skip(half).ToList()))
                yield return p;
        }

        private async Task SendAsync(string payload)
        {
            using var content = new StringContent(payload, Encoding.UTF8, "application/json");
            using var response = await _http.PostAsync(_endpoint, content).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
                return;

            var status = (int)response.StatusCode;
            var body = response.Content == null ? "" : await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            // 429 (quá tải) và 5xx là lỗi tạm thời: ném lỗi để Serilog giữ lô lại và gửi lại sau.
            if (status == 429 || status >= 500)
                throw new LogHubUnavailableException($"LogHub trả {status}: {body}");

            // 400/401/413...: gửi lại cũng không khác, nên bỏ lô và ghi vào SelfLog để người dùng biết.
            SelfLog.WriteLine("LogHub từ chối lô log ({0} {1}): {2}", status, response.StatusCode, body);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                SelfLog.WriteLine("Kiểm tra lại apiKey của LogHub (key sai hoặc đã bị thu hồi).");
        }

        public void Dispose() => _http.Dispose();
    }

    /// <summary>LogHub tạm thời không nhận log (quá tải hoặc lỗi server).</summary>
    public sealed class LogHubUnavailableException : Exception
    {
        public LogHubUnavailableException(string message) : base(message) { }
    }
}
