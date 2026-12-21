using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Serilog.Events;
using Serilog.Formatting.Json;

namespace LogHub.Serilog.Sink
{
    /// <summary>Chuyển LogEvent của Serilog sang định dạng JSON mà API /api/v1/logs của LogHub nhận.</summary>
    internal sealed class LogHubJsonFormatter
    {
        private static readonly JsonValueFormatter ValueFormatter = new JsonValueFormatter(typeTagName: null);
        private readonly IFormatProvider? _formatProvider;

        public LogHubJsonFormatter(IFormatProvider? formatProvider = null)
        {
            _formatProvider = formatProvider;
        }

        public string FormatBatch(IEnumerable<LogEvent> events)
        {
            var output = new StringWriter(CultureInfo.InvariantCulture);
            output.Write('[');
            var first = true;
            foreach (var e in events)
            {
                if (!first)
                    output.Write(',');
                first = false;
                Format(e, output);
            }
            output.Write(']');
            return output.ToString();
        }

        public void Format(LogEvent e, TextWriter output)
        {
            output.Write("{\"timestamp\":\"");
            output.Write(e.Timestamp.ToString("O", CultureInfo.InvariantCulture));
            output.Write("\",\"level\":\"");
            output.Write(e.Level.ToString());
            output.Write("\",\"messageTemplate\":");
            JsonValueFormatter.WriteQuotedJsonString(e.MessageTemplate.Text, output);
            output.Write(",\"message\":");
            JsonValueFormatter.WriteQuotedJsonString(e.RenderMessage(_formatProvider), output);

            if (e.Exception != null)
            {
                output.Write(",\"exception\":");
                JsonValueFormatter.WriteQuotedJsonString(e.Exception.ToString(), output);
            }

            if (e.TraceId != null)
            {
                output.Write(",\"traceId\":\"");
                output.Write(e.TraceId.Value.ToHexString());
                output.Write('"');
            }

            if (e.SpanId != null)
            {
                output.Write(",\"spanId\":\"");
                output.Write(e.SpanId.Value.ToHexString());
                output.Write('"');
            }

            if (e.Properties.Count > 0)
            {
                output.Write(",\"properties\":{");
                var firstProperty = true;
                foreach (var property in e.Properties)
                {
                    if (!firstProperty)
                        output.Write(',');
                    firstProperty = false;
                    JsonValueFormatter.WriteQuotedJsonString(property.Key, output);
                    output.Write(':');
                    ValueFormatter.Format(property.Value, output);
                }
                output.Write('}');
            }

            output.Write('}');
        }
    }
}
