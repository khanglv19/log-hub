namespace LogHub.Shared.Logs;

/// <summary>Mức độ log, lưu trong MongoDB dạng số để lọc theo khoảng (vd: lvl &gt;= Warning).</summary>
public enum LogLevelNo
{
    Verbose = 0,
    Debug = 1,
    Information = 2,
    Warning = 3,
    Error = 4,
    Fatal = 5
}

public static class LogLevelParser
{
    private static readonly Dictionary<string, LogLevelNo> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["verbose"] = LogLevelNo.Verbose, ["trace"] = LogLevelNo.Verbose, ["vrb"] = LogLevelNo.Verbose,
        ["debug"] = LogLevelNo.Debug, ["dbg"] = LogLevelNo.Debug,
        ["information"] = LogLevelNo.Information, ["info"] = LogLevelNo.Information, ["inf"] = LogLevelNo.Information,
        ["warning"] = LogLevelNo.Warning, ["warn"] = LogLevelNo.Warning, ["wrn"] = LogLevelNo.Warning,
        ["error"] = LogLevelNo.Error, ["err"] = LogLevelNo.Error, ["eror"] = LogLevelNo.Error,
        ["fatal"] = LogLevelNo.Fatal, ["critical"] = LogLevelNo.Fatal, ["ftl"] = LogLevelNo.Fatal,
    };

    /// <summary>Đọc mức độ từ tên (Serilog, Microsoft.Extensions.Logging, log4j...). Thiếu thì coi là Information.</summary>
    public static bool TryParse(string? value, out LogLevelNo level)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            level = LogLevelNo.Information;
            return true;
        }

        if (Aliases.TryGetValue(value.Trim(), out level))
            return true;

        if (int.TryParse(value, out var n) && n is >= 0 and <= 5)
        {
            level = (LogLevelNo)n;
            return true;
        }

        level = default;
        return false;
    }
}
