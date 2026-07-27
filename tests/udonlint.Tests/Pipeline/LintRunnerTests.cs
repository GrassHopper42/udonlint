using UdonLint.Pipeline;

namespace UdonLint.Tests.Pipeline;

public sealed class LintRunnerTests
{
    [Fact]
    public void Direct_file_runs_without_configuration()
    {
        using var workspace = new TestWorkspace();
        var path = workspace.Write("Clean.cs", "public class Clean { }\n");
        var result = new LintRunner().Run(new LintRequest(workspace.Root, null, [path]));
        Assert.Empty(result.Errors);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Diagnostics_are_sorted_with_full_tie_breaker()
    {
        using var workspace = new TestWorkspace();
        var a = workspace.Write("b.cs", "public class B { public void Update() { Find(); GetComponent<int>(); } }\n");
        var b = workspace.Write("a.cs", "public class A { public void Update() { VRCPlayerApi.GetPlayerById(1); } }\n");
        var result = new LintRunner().Run(new LintRequest(workspace.Root, null, [a, b]));
        Assert.Equal(result.Diagnostics, result.Diagnostics
            .OrderBy(item => item.Location.Path, StringComparer.Ordinal)
            .ThenBy(item => item.Location.Line).ThenBy(item => item.Location.Column)
            .ThenBy(item => item.RuleId, StringComparer.Ordinal)
            .ThenBy(item => item.SubPattern, StringComparer.Ordinal));
    }
}
