using System.Text.Json;
using UdonLint.Pipeline;

namespace UdonLint.Tests;

public sealed class ProgramEntryTests
{
    [Fact]
    public void Exit_priority_is_internal_config_issue_clean()
    {
        var diagnostic = MakeDiagnostic(DiagnosticSeverity.Error);
        Assert.Equal(3, ProgramEntry.ToExitCode(new LintResult([diagnostic], [new ConfigError("config"), new FileError("x", "file")], []), DiagnosticSeverity.Error));
        Assert.Equal(2, ProgramEntry.ToExitCode(new LintResult([diagnostic], [new ConfigError("config")], []), DiagnosticSeverity.Error));
        Assert.Equal(1, ProgramEntry.ToExitCode(new LintResult([diagnostic], [], []), DiagnosticSeverity.Error));
        Assert.Equal(0, ProgramEntry.ToExitCode(LintResult.Empty(), DiagnosticSeverity.Error));
    }

    [Fact]
    public void Cli_exit_matrix_covers_zero_through_three()
    {
        using var workspace = new TestWorkspace();
        workspace.Write("clean.cs", "public class Clean { }\n");
        workspace.Write("issue.cs", "[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)] public class Issue { [UdonSynced] public string text; }\n");
        Assert.Equal(0, Run(["clean.cs"], workspace.Root).ExitCode);
        Assert.Equal(1, Run(["issue.cs"], workspace.Root).ExitCode);
        Assert.Equal(2, Run([], workspace.Root).ExitCode);
        Assert.Equal(3, Run(["missing.cs"], workspace.Root).ExitCode);
    }

    [Fact]
    public void Strict_lowers_threshold_to_warning()
    {
        using var workspace = new TestWorkspace();
        workspace.Write("warning.cs", "public class Warning { [UdonSynced] public int score; }\n");
        Assert.Equal(0, Run(["warning.cs"], workspace.Root).ExitCode);
        Assert.Equal(1, Run(["--strict", "warning.cs"], workspace.Root).ExitCode);
    }

    [Fact]
    public void Json_stdout_contains_only_one_json_document_and_stderr_is_empty()
    {
        using var workspace = new TestWorkspace();
        workspace.Write("한글.cs", "public class 한글식별자 { }\n");
        var run = Run(["--format=json", "한글.cs"], workspace.Root);
        using var document = JsonDocument.Parse(run.Stdout);
        Assert.Equal(1, document.RootElement.GetProperty("schema_version").GetInt32());
        Assert.StartsWith("{", run.Stdout);
        Assert.Empty(run.Stderr);
    }

    [Fact]
    public void Determinism_survives_repeated_and_shuffled_inputs()
    {
        using var workspace = new TestWorkspace();
        workspace.Write("z.cs", "public class Z { public void Update() { Find(); } }\n");
        workspace.Write("a.cs", "public class A { public void Update() { GetComponent<int>(); } }\n");
        var first = Run(["--format=json", "z.cs", "a.cs"], workspace.Root).Stdout;
        var second = Run(["--format=json", "z.cs", "a.cs"], workspace.Root).Stdout;
        var shuffled = Run(["--format=json", "a.cs", "z.cs"], workspace.Root).Stdout;
        Assert.Equal(first, second);
        Assert.Equal(first, shuffled);
    }

    [Fact]
    public void Bom_crlf_and_korean_identifier_are_accepted_with_normalized_path()
    {
        using var workspace = new TestWorkspace();
        workspace.Write("Assets/한글.cs", "public class 한글식별자 {\r\n    [UdonSynced] public int 값;\r\n}\r\n", new System.Text.UTF8Encoding(true));
        var run = Run(["--format=json", "Assets\\한글.cs"], workspace.Root);
        Assert.Equal(0, run.ExitCode);
        Assert.Contains("Assets/한글.cs", run.Stdout, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--wat")]
    [InlineData("--format")]
    [InlineData("--config")]
    public void Invalid_cli_syntax_is_usage_error(string argument)
    {
        using var workspace = new TestWorkspace();
        Assert.Equal(2, Run([argument], workspace.Root).ExitCode);
    }

    [Fact]
    public void Help_and_version_write_stdout_and_succeed()
    {
        using var workspace = new TestWorkspace();
        var help = Run(["--help"], workspace.Root);
        var version = Run(["--version"], workspace.Root);
        Assert.Equal(0, help.ExitCode);
        Assert.Contains("Usage:", help.Stdout, StringComparison.Ordinal);
        Assert.Equal(0, version.ExitCode);
        Assert.Equal("0.0.1", version.Stdout.Trim());
    }

    [Fact]
    public void Double_dash_treats_everything_after_as_file_paths()
    {
        using var workspace = new TestWorkspace();
        workspace.Write("clean.cs", "public class Clean { }\n");
        Assert.Equal(0, Run(["--", "clean.cs"], workspace.Root).ExitCode);
        Assert.Equal(3, Run(["--", "--strict"], workspace.Root).ExitCode);
    }

    [Fact]
    public void Format_space_form_accepts_json_and_human_and_rejects_unknown()
    {
        using var workspace = new TestWorkspace();
        workspace.Write("clean.cs", "public class Clean { }\n");
        var json = Run(["--format", "json", "clean.cs"], workspace.Root);
        Assert.Equal(0, json.ExitCode);
        using var document = JsonDocument.Parse(json.Stdout);
        Assert.Equal(1, document.RootElement.GetProperty("schema_version").GetInt32());
        Assert.Equal(0, Run(["--format", "human", "clean.cs"], workspace.Root).ExitCode);
        Assert.Equal(2, Run(["--format", "xml", "clean.cs"], workspace.Root).ExitCode);
    }

    [Fact]
    public void Unknown_flag_before_format_json_still_answers_in_json()
    {
        using var workspace = new TestWorkspace();
        var run = Run(["--oops", "--format", "json"], workspace.Root);
        Assert.Equal(2, run.ExitCode);
        using var document = JsonDocument.Parse(run.Stdout);
        var error = Assert.Single(document.RootElement.GetProperty("errors").EnumerateArray());
        Assert.Equal("config", error.GetProperty("kind").GetString());
        Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));
    }

    [Fact]
    public void Human_format_writes_plain_diagnostics_without_ansi_escapes()
    {
        using var workspace = new TestWorkspace();
        workspace.Write("Assets/issue.cs", "[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)] public class Issue { [UdonSynced] public string text; }\n");
        var run = Run(["Assets/issue.cs"], workspace.Root);
        Assert.Equal(1, run.ExitCode);
        Assert.Contains("C001", run.Stdout, StringComparison.Ordinal);
        Assert.Contains("Assets/issue.cs", run.Stdout, StringComparison.Ordinal);
        Assert.Matches(@"Assets/issue\.cs:\d+:\d+ ", run.Stdout);
        Assert.Empty(run.Stderr);
        Assert.DoesNotContain('\u001b', run.Stdout);
    }

    [Fact]
    public void Config_followed_by_flag_is_usage_error_and_scan_still_sees_format()
    {
        using var workspace = new TestWorkspace();
        var run = Run(["--config", "--format", "json"], workspace.Root);
        Assert.Equal(2, run.ExitCode);
        using var document = JsonDocument.Parse(run.Stdout);
        Assert.Equal("config", document.RootElement.GetProperty("errors")[0].GetProperty("kind").GetString());
    }

    [Fact]
    public void Format_followed_by_flag_does_not_swallow_submode()
    {
        using var workspace = new TestWorkspace();
        var run = Run(["--format", "--list-suppressions"], workspace.Root);
        Assert.Equal(2, run.ExitCode);
        Assert.Contains("오류", run.Stdout, StringComparison.Ordinal);
        Assert.Contains("억제", run.Stdout, StringComparison.Ordinal);
    }

    [Fact]
    public void Tolerant_scan_uses_last_format_value_on_parse_error()
    {
        using var workspace = new TestWorkspace();
        var run = Run(["--oops", "--format", "json", "--format=human"], workspace.Root);
        Assert.Equal(2, run.ExitCode);
        Assert.False(run.Stdout.StartsWith('{'));
    }

    [Fact]
    public void List_suppressions_submode_survives_parse_error()
    {
        using var workspace = new TestWorkspace();
        var run = Run(["--list-suppressions", "--oops", "--format=json"], workspace.Root);
        Assert.Equal(2, run.ExitCode);
        using var document = JsonDocument.Parse(run.Stdout);
        Assert.True(document.RootElement.TryGetProperty("suppressions", out _));
    }

    [Fact]
    public void Tolerant_scan_stops_at_double_dash()
    {
        using var workspace = new TestWorkspace();
        var run = Run(["--oops", "--", "--format=json"], workspace.Root);
        Assert.Equal(2, run.ExitCode);
        Assert.False(run.Stdout.StartsWith('{'));
    }

    private static Diagnostic MakeDiagnostic(DiagnosticSeverity severity) => new(
        "TEST", "test", severity, new SourceLocation("test.cs", 1, 1), "설명", "수정", FixConfidence.Certain);

    internal static CliRun Run(string[] args, string workingDirectory)
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        var exitCode = ProgramEntry.Run(args, stdout, stderr, workingDirectory);
        return new CliRun(exitCode, stdout.ToString(), stderr.ToString());
    }
}

internal sealed record CliRun(int ExitCode, string Stdout, string Stderr);
