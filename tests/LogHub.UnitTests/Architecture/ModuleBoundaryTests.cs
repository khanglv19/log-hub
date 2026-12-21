using System.Reflection;
using NetArchTest.Rules;

namespace LogHub.UnitTests.Architecture;

/// <summary>
/// Giữ ranh giới của Modular Monolith: module chỉ được phụ thuộc LogHub.Shared, không phụ thuộc module khác.
/// Vi phạm thì test đỏ và CI chặn lại.
/// </summary>
public class ModuleBoundaryTests
{
    private static readonly Dictionary<string, Assembly> Modules = new()
    {
        ["LogHub.Ingestion"] = typeof(LogHub.Ingestion.IngestionModule).Assembly,
        ["LogHub.Query"] = typeof(LogHub.Query.QueryModule).Assembly,
        ["LogHub.Management"] = typeof(LogHub.Management.ManagementModule).Assembly,
        ["LogHub.Alerting"] = typeof(LogHub.Alerting.AlertingModule).Assembly,
    };

    public static TheoryData<string> ModuleNames => new(Modules.Keys);

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Module_does_not_depend_on_other_modules(string module)
    {
        var others = Modules.Keys.Where(m => m != module).Append("LogHub.Api").ToArray();

        var result = Types.InAssembly(Modules[module])
            .ShouldNot().HaveDependencyOnAny(others)
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"{module} phụ thuộc module khác: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void Shared_does_not_depend_on_any_module()
    {
        var result = Types.InAssembly(typeof(LogHub.Shared.Logs.LogDocument).Assembly)
            .ShouldNot().HaveDependencyOnAny([.. Modules.Keys, "LogHub.Api"])
            .GetResult();
        Assert.True(result.IsSuccessful);
    }
}
