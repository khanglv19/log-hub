namespace LogHub.Query.Application;

/// <summary>Bộ lọc cho trang tổng quan. Mặc định 24 giờ gần nhất.</summary>
public sealed class StatsRequest
{
    public string? App { get; set; }
    public string? Env { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}

/// <summary>Một cột trên biểu đồ: số log theo từng mức độ (chỉ số mảng = LogLevelNo).</summary>
public sealed record StatsBucketDto(DateTime Time, int[] Counts);

public sealed record AppStatsDto(string App, long Total, long Warnings, long Errors);

public sealed record TopErrorDto(string TemplateHash, string App, int Level, string LevelName, long Count, DateTime LastSeen, string Message);

public sealed record StatsOverviewDto(
    DateTime From,
    DateTime To,
    int BucketMinutes,
    IReadOnlyList<StatsBucketDto> Series,
    long[] Totals,
    IReadOnlyList<AppStatsDto> Apps,
    IReadOnlyList<TopErrorDto> TopErrors);
