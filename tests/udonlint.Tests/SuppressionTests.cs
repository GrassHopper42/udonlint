using UdonLint.Output;
using UdonLint.Pipeline;
using UdonLint.Suppression;
using VerifyXunit;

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

    [Fact]
    public void List_suppressions_exit_code_ignores_diagnostics()
    {
        using var workspace = new TestWorkspace();
        workspace.Write("Test.cs", "public class Test {\npublic void Update() {\n// udonlint: disable-next-line P001 -- 프레임당 한 번 보장\nFind();\nGameObject.Find(\"Target\");\n}\n}\n");
        Assert.Equal(1, ProgramEntryTests.Run(["--strict", "Test.cs"], workspace.Root).ExitCode);
        Assert.Equal(0, ProgramEntryTests.Run(["--strict", "--list-suppressions", "Test.cs"], workspace.Root).ExitCode);
    }

    [Fact]
    public void List_suppressions_missing_file_returns_exit_three()
    {
        using var workspace = new TestWorkspace();
        Assert.Equal(3, ProgramEntryTests.Run(["--list-suppressions", "missing.cs"], workspace.Root).ExitCode);
    }

    [Fact]
    public void List_suppressions_broken_config_returns_exit_two()
    {
        using var workspace = new TestWorkspace();
        workspace.Write(".udonlint.json", "{");
        Assert.Equal(2, ProgramEntryTests.Run(["--list-suppressions"], workspace.Root).ExitCode);
    }

    [Fact]
    public Task Suppressions_json_contract()
    {
        var result = new LintResult(
            [],
            [new ConfigError("설정 오류 예시"), new FileError("Assets/깨짐.cs", "파일 오류 예시"), new InternalError("내부 오류 예시")],
            [new SuppressionRecord("Assets/한글.cs", 3, ["P001"], "프레임당 한 번 보장", true)]);
        return Verifier.Verify(JsonFormatter.FormatSuppressions(result));
    }
}
