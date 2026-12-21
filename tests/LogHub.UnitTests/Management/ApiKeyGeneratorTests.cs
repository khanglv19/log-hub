using LogHub.Management.Apps;
using LogHub.Shared.Contracts;
using LogHub.Shared.Logs;

namespace LogHub.UnitTests.Management;

public class ApiKeyGeneratorTests
{
    [Fact]
    public void Production_keys_use_live_prefix_and_other_envs_use_test_prefix()
    {
        Assert.StartsWith("lh_live_", ApiKeyGenerator.Generate("production"));
        Assert.StartsWith("lh_test_", ApiKeyGenerator.Generate("staging"));
    }

    [Fact]
    public void Generated_keys_are_valid_random_and_hash_deterministically()
    {
        var a = ApiKeyGenerator.Generate("production");
        var b = ApiKeyGenerator.Generate("production");

        Assert.True(ApiKeyGenerator.LooksValid(a));
        Assert.NotEqual(a, b);
        Assert.Equal(ApiKeyGenerator.Hash(a), ApiKeyGenerator.Hash(a));
        Assert.Equal(64, ApiKeyGenerator.Hash(a).Length);
        Assert.Equal(a[..12], ApiKeyGenerator.DisplayPrefix(a));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("lh_live_short")]
    [InlineData("xx_live_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void Malformed_keys_are_rejected_without_db_lookup(string? key) => Assert.False(ApiKeyGenerator.LooksValid(key));

    [Fact]
    public void Retention_policy_picks_days_by_level()
    {
        var policy = RetentionPolicy.Default;
        Assert.Equal(3, policy.DaysFor(LogLevelNo.Verbose));
        Assert.Equal(3, policy.DaysFor(LogLevelNo.Debug));
        Assert.Equal(30, policy.DaysFor(LogLevelNo.Information));
        Assert.Equal(90, policy.DaysFor(LogLevelNo.Warning));
        Assert.Equal(90, policy.DaysFor(LogLevelNo.Fatal));
    }

    [Theory]
    [InlineData("hardwarehub", true)]
    [InlineData("hardware-hub-2", true)]
    [InlineData("HardwareHub", false)]
    [InlineData("ab", false)]
    [InlineData("-abc", false)]
    [InlineData("a b c", false)]
    public void Slug_rules(string slug, bool valid)
    {
        var errors = AppValidation.ValidateCreate(new CreateAppRequest(slug, "Tên", null, null));
        Assert.Equal(valid, !errors.ContainsKey("slug"));
    }

    [Fact]
    public void Retention_must_be_between_1_and_365_days()
    {
        var errors = AppValidation.ValidateUpdate(new UpdateAppRequest("Tên", null, new RetentionDto(0, 30, 400), true));
        Assert.True(errors.ContainsKey("retention"));
    }
}
