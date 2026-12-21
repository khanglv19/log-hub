using LogHub.Alerting.Domain;

namespace LogHub.Alerting.Application;

/// <summary>Phần thông tin của một log mà bộ đánh giá cần (lấy từ change stream).</summary>
public sealed record LogEvent(string Id, string App, string Env, int Level, string Message);

/// <summary>Logic thuần, không đụng CSDL: log có khớp luật không. Dễ viết unit test.</summary>
public static class RuleMatcher
{
    public static bool Matches(AlertRuleDocument rule, LogEvent log) =>
        rule.Enabled
        && log.Level >= rule.MinLevel
        && (rule.App is null || string.Equals(rule.App, log.App, StringComparison.Ordinal))
        && (rule.Env is null || string.Equals(rule.Env, log.Env, StringComparison.Ordinal))
        && (rule.Contains is null || log.Message.Contains(rule.Contains, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Cửa sổ trượt đếm số log khớp trong N phút gần nhất cho một luật. Chỉ giữ tối đa <c>threshold</c> mốc thời gian
/// nên bộ nhớ không phình ra dù log đổ về rất nhiều.
/// </summary>
public sealed class SlidingWindow(int threshold, TimeSpan window)
{
    private readonly Queue<DateTime> _hits = new();

    public int Threshold { get; } = threshold;
    public TimeSpan Window { get; } = window;

    /// <summary>Ghi nhận một log; trả về số log trong cửa sổ (tối đa bằng ngưỡng).</summary>
    public int Add(DateTime now)
    {
        Trim(now);
        _hits.Enqueue(now);
        while (_hits.Count > Threshold)
            _hits.Dequeue();
        return _hits.Count;
    }

    public bool Reached => _hits.Count >= Threshold;

    public void Reset() => _hits.Clear();

    private void Trim(DateTime now)
    {
        var cutoff = now - Window;
        while (_hits.Count > 0 && _hits.Peek() <= cutoff)
            _hits.Dequeue();
    }
}
