using MongoDB.Bson.Serialization.Attributes;

namespace LogHub.Shared.Logs;

/// <summary>Một điểm đếm trong time-series collection <c>log_metrics</c>: số log theo phút × ứng dụng × môi trường × mức độ.</summary>
public sealed class LogMetricDocument
{
    [BsonElement("ts")]
    public DateTime Minute { get; set; }

    [BsonElement("meta")]
    public LogMetricMeta Meta { get; set; } = new();

    [BsonElement("count")]
    public int Count { get; set; }
}

public sealed class LogMetricMeta
{
    [BsonElement("app")]
    public string App { get; set; } = "";

    [BsonElement("env")]
    public string Env { get; set; } = "";

    [BsonElement("lvl")]
    public int Level { get; set; }
}
