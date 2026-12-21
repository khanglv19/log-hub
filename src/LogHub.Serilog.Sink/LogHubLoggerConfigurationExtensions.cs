using System;
using LogHub.Serilog.Sink;
using Serilog.Configuration;
using Serilog.Core;
using Serilog.Events;

// Đặt trong namespace Serilog để WriteTo.LogHub(...) dùng được ngay sau khi cài gói.
namespace Serilog
{
    public static class LogHubLoggerConfigurationExtensions
    {
        /// <summary>
        /// Gửi log tới LogHub. Log được gom lô và gửi nền; nếu LogHub không chạy, tối đa <paramref name="queueLimit"/>
        /// log được giữ trong bộ nhớ, quá mức thì log mới phát sinh bị bỏ. Ứng dụng không bao giờ bị chặn vì LogHub.
        /// </summary>
        /// <param name="sinkConfiguration">Cấu hình sink của Serilog.</param>
        /// <param name="serverUrl">Địa chỉ LogHub, vd: http://localhost:5080.</param>
        /// <param name="apiKey">API key tạo trên màn hình Ứng dụng &amp; API key.</param>
        /// <param name="restrictedToMinimumLevel">Mức tối thiểu gửi tới LogHub.</param>
        /// <param name="batchSizeLimit">Số log tối đa mỗi lần gửi (server nhận tối đa 1.000).</param>
        /// <param name="period">Chu kỳ gửi, mặc định 2 giây.</param>
        /// <param name="queueLimit">Số log tối đa giữ trong bộ nhớ khi chưa gửi được.</param>
        /// <param name="levelSwitch">Công tắc đổi mức log lúc đang chạy.</param>
        /// <param name="formatProvider">Định dạng số, ngày khi dựng message.</param>
        public static LoggerConfiguration LogHub(
            this LoggerSinkConfiguration sinkConfiguration,
            string serverUrl,
            string apiKey,
            LogEventLevel restrictedToMinimumLevel = LevelAlias.Minimum,
            int batchSizeLimit = 500,
            TimeSpan? period = null,
            int queueLimit = 10_000,
            LoggingLevelSwitch? levelSwitch = null,
            IFormatProvider? formatProvider = null)
        {
            if (sinkConfiguration == null) throw new ArgumentNullException(nameof(sinkConfiguration));
            if (batchSizeLimit < 1 || batchSizeLimit > 1000)
                throw new ArgumentOutOfRangeException(nameof(batchSizeLimit), "batchSizeLimit phải từ 1 đến 1000.");

            var sink = new LogHubSink(serverUrl, apiKey, formatProvider);
            var options = new BatchingOptions
            {
                BatchSizeLimit = batchSizeLimit,
                BufferingTimeLimit = period ?? TimeSpan.FromSeconds(2),
                QueueLimit = queueLimit,
                EagerlyEmitFirstEvent = true,
                RetryTimeLimit = TimeSpan.FromMinutes(10),
            };
            return sinkConfiguration.Sink(sink, options, restrictedToMinimumLevel, levelSwitch);
        }
    }
}
