using LogHub.Alerting.Application;
using LogHub.Alerting.Domain;
using MongoDB.Bson;

namespace LogHub.UnitTests.Alerting;

public class AlertingLogicTests
{
    private static AlertRuleDocument Rule(string? app = null, string? env = null, int minLevel = 4, string? contains = null, bool enabled = true) =>
        new() { Id = ObjectId.GenerateNewId(), Name = "r", App = app, Env = env, MinLevel = minLevel, Contains = contains, Enabled = enabled };

    private static LogEvent Log(int level = 4, string app = "shop", string env = "production", string msg = "Lỗi kết nối SQL") =>
        new("id", app, env, level, msg);

    [Fact]
    public void Matches_level_app_env_and_text_case_insensitive()
    {
        Assert.True(RuleMatcher.Matches(Rule(), Log()));
        Assert.True(RuleMatcher.Matches(Rule(app: "shop", env: "production", contains: "sql"), Log()));
        Assert.False(RuleMatcher.Matches(Rule(), Log(level: 3)));
        Assert.False(RuleMatcher.Matches(Rule(app: "bank"), Log()));
        Assert.False(RuleMatcher.Matches(Rule(env: "staging"), Log()));
        Assert.False(RuleMatcher.Matches(Rule(contains: "timeout"), Log()));
        Assert.False(RuleMatcher.Matches(Rule(enabled: false), Log()));
    }

    [Fact]
    public void Sliding_window_counts_only_recent_hits()
    {
        var w = new SlidingWindow(3, TimeSpan.FromMinutes(5));
        var t0 = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);
        Assert.Equal(1, w.Add(t0));
        Assert.Equal(2, w.Add(t0.AddMinutes(1)));
        Assert.False(w.Reached);
        // Lần đầu đã ra khỏi cửa sổ 5 phút.
        Assert.Equal(2, w.Add(t0.AddMinutes(5)));
        Assert.Equal(3, w.Add(t0.AddMinutes(5.5)));
        Assert.True(w.Reached);
        w.Reset();
        Assert.False(w.Reached);
    }

    [Fact]
    public void Sliding_window_never_keeps_more_than_threshold()
    {
        var w = new SlidingWindow(2, TimeSpan.FromMinutes(5));
        var t = DateTime.UtcNow;
        for (var i = 0; i < 1000; i++)
            Assert.True(w.Add(t) <= 2);
    }

    [Fact]
    public void Message_escapes_html_from_logs()
    {
        var alert = new AlertDocument
        {
            Id = ObjectId.GenerateNewId(), RuleName = "Lỗi <b>", App = "shop", Env = "production", MinLevel = 4,
            Count = 3, Threshold = 3, WindowMinutes = 5, SampleLevel = 4, SampleMessage = "a < b & <script>",
            FiredAt = new DateTime(2026, 12, 21, 3, 0, 0, DateTimeKind.Utc),
        };
        var text = AlertMessageFormatter.Format(alert, "http://localhost:3000/", TimeZoneInfo.CreateCustomTimeZone("t", TimeSpan.FromHours(7), "t", "t"));
        Assert.Contains("Lỗi &lt;b&gt;", text);
        Assert.Contains("a &lt; b &amp; &lt;script&gt;", text);
        Assert.Contains("3 log mức Error trở lên trong 5 phút", text);
        Assert.Contains("21/12/2026 10:00:00", text);
        Assert.Contains($"http://localhost:3000/alerts?id={alert.Id}", text);
    }

    [Theory]
    [InlineData("123456789", true)]
    [InlineData("-1001234567890", true)]
    [InlineData("@kenh_canh_bao", true)]
    [InlineData("abc", false)]
    [InlineData("12 34", false)]
    public void Validates_telegram_chat_id(string chatId, bool ok)
    {
        var errors = AlertValidation.Validate(new AlertRuleRequest("Lỗi", true, null, null, 4, null, 1, 5, 30, chatId));
        Assert.Equal(ok, !errors.ContainsKey("telegramChatId"));
    }

    [Fact]
    public void Rejects_out_of_range_numbers()
    {
        var errors = AlertValidation.Validate(new AlertRuleRequest("", true, null, null, 9, null, 0, 0, -1, null));
        Assert.Equal(new[] { "cooldownMinutes", "minLevel", "name", "threshold", "windowMinutes" }, errors.Keys.Order().ToArray());
    }
}
