using UdonLint.Pipeline;

namespace UdonLint.Tests;

public sealed class SuppressionTests
{
    [Fact]
    public void Unknown_id_invalidates_entire_suppression()
    {
        using var workspace = new TestWorkspace();
        var file = workspace.Write("Test.cs", "public class Test {\n// udonlint: disable-next-line C001, Z999 -- 혼합 ID\n[UdonSynced] public int score;\n}\n");
        var result = new LintRunner().Run(new LintRequest(workspace.Root, null, [file]));
        Assert.Contains(result.Diagnostics, item => item.RuleId == "M002");
        Assert.Contains(result.Diagnostics, item => item.RuleId == "C001");
    }

    [Fact]
    public void List_suppressions_dumps_reasons()
    {
        using var workspace = new TestWorkspace();
        workspace.Write("Test.cs", "public class Test {\n// udonlint: disable-next-line P001 -- 프레임당 한 번 보장\npublic void Update() { Find(); }\n}\n");
        var run = ProgramEntryTests.Run(["--format=json", "--list-suppressions", "Test.cs"], workspace.Root);
        Assert.Contains("프레임당 한 번 보장", run.Stdout, StringComparison.Ordinal);
        Assert.Contains("P001", run.Stdout, StringComparison.Ordinal);
    }
}
