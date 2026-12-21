using System.Text.Json;
using LogHub.Ingestion.Application;
using LogHub.Shared.Contracts;
using LogHub.Shared.Logs;

namespace LogHub.UnitTests.Ingestion;

public class LogNormalizerTests
{
    private static readonly DateTime Now = new(2026, 12, 21, 2, 0, 0, DateTimeKind.Utc);
    private static readonly ApiKeyIdentity Identity = new("k1", "a1", "hardwarehub", "production", new RetentionPolicy(3, 30, 90));
    private readonly LogNormalizer _normalizer = new(new IngestionOptions { MaxMessageLength = 50 });

    private static Dictionary<string, JsonElement> Props(string json)
        => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!;

    [Fact]
    public void Invalid_level_is_rejected()
    {
        var (doc, error) = _normalizer.Normalize(new IngestEvent { Level = "loud", Message = "x" }, Identity, Now);
        Assert.Null(doc);
        Assert.Contains("loud", error);
    }

    [Fact]
    public void Missing_message_and_template_is_rejected()
    {
        var (doc, error) = _normalizer.Normalize(new IngestEvent { Level = "Error" }, Identity, Now);
        Assert.Null(doc);
        Assert.NotNull(error);
    }

    [Fact]
    public void Message_falls_back_to_template_and_level_defaults_to_information()
    {
        var (doc, _) = _normalizer.Normalize(new IngestEvent { MessageTemplate = "Khởi động {App}" }, Identity, Now);
        Assert.NotNull(doc);
        Assert.Equal("Khởi động {App}", doc.Message);
        Assert.Equal(LogLevelNo.Information, doc.Level);
        Assert.Equal(Now, doc.Timestamp);
    }

    [Fact]
    public void App_env_and_expiry_come_from_the_api_key()
    {
        var ts = Now.AddHours(-1);
        var (debug, _) = _normalizer.Normalize(new IngestEvent { Level = "Debug", Message = "d", Timestamp = ts }, Identity, Now);
        var (info, _) = _normalizer.Normalize(new IngestEvent { Level = "Information", Message = "i", Timestamp = ts }, Identity, Now);
        var (error, _) = _normalizer.Normalize(new IngestEvent { Level = "Error", Message = "e", Timestamp = ts }, Identity, Now);

        Assert.Equal("hardwarehub", debug!.App);
        Assert.Equal("production", debug.Env);
        Assert.Equal(ts.AddDays(3), debug.ExpireAt);
        Assert.Equal(ts.AddDays(30), info!.ExpireAt);
        Assert.Equal(ts.AddDays(90), error!.ExpireAt);
    }

    [Fact]
    public void Timestamp_far_in_the_future_is_clamped_to_now()
    {
        var (doc, _) = _normalizer.Normalize(new IngestEvent { Message = "x", Timestamp = Now.AddHours(3) }, Identity, Now);
        Assert.Equal(Now, doc!.Timestamp);
    }

    [Fact]
    public void Long_message_is_truncated()
    {
        var (doc, _) = _normalizer.Normalize(new IngestEvent { Message = new string('a', 200) }, Identity, Now);
        Assert.StartsWith(new string('a', 50), doc!.Message);
        Assert.EndsWith("[đã cắt]", doc.Message);
    }

    [Fact]
    public void SourceContext_and_MachineName_are_promoted_and_keys_are_made_safe()
    {
        var e = new IngestEvent
        {
            Message = "x",
            Properties = Props("""{"SourceContext":"HardwareHub.Sales","MachineName":"KHANG-PC","a.b":1,"$where":"x","Nested":{"c.d":[1,2]}}"""),
        };
        var (doc, _) = _normalizer.Normalize(e, Identity, Now);

        Assert.Equal("HardwareHub.Sales", doc!.SourceContext);
        Assert.Equal("KHANG-PC", doc.Host);
        Assert.False(doc.Properties!.Contains("SourceContext"));
        Assert.Equal(1, doc.Properties["a_b"].AsInt32);
        Assert.True(doc.Properties.Contains("_where"));
        Assert.Equal(2, doc.Properties["Nested"]["c_d"].AsBsonArray.Count);
    }

    [Fact]
    public void Exception_type_and_message_are_parsed_from_first_line()
    {
        var ex = _normalizer.ParseException("System.InvalidOperationException: Hết hàng\r\n   at Shop.Sell()");
        Assert.Equal("System.InvalidOperationException", ex!.Type);
        Assert.Equal("Hết hàng", ex.Message);
        Assert.Contains("Shop.Sell", ex.Raw);
    }

    [Fact]
    public void Exception_without_type_keeps_first_line_as_message()
    {
        var ex = _normalizer.ParseException("kết nối bị ngắt");
        Assert.Null(ex!.Type);
        Assert.Equal("kết nối bị ngắt", ex.Message);
    }

    [Fact]
    public void Template_hash_groups_messages_that_differ_only_by_numbers()
    {
        Assert.Equal(LogNormalizer.TemplateHash(null, "Đơn 123 lỗi"), LogNormalizer.TemplateHash(null, "Đơn 456 lỗi"));
        Assert.NotEqual(LogNormalizer.TemplateHash(null, "Đơn 123 lỗi"), LogNormalizer.TemplateHash(null, "Phiếu 123 lỗi"));
        Assert.Equal(LogNormalizer.TemplateHash("A {X}", "A 1"), LogNormalizer.TemplateHash("A {X}", "A 2"));
    }

    [Theory]
    [InlineData("information", LogLevelNo.Information)]
    [InlineData("WARN", LogLevelNo.Warning)]
    [InlineData("critical", LogLevelNo.Fatal)]
    [InlineData("trace", LogLevelNo.Verbose)]
    [InlineData("4", LogLevelNo.Error)]
    public void Level_aliases_are_understood(string input, LogLevelNo expected)
    {
        Assert.True(LogLevelParser.TryParse(input, out var level));
        Assert.Equal(expected, level);
    }
}
