using UdonLint.Pipeline;

namespace UdonLint.Tests;

public sealed class ConfigurationTests
{
    [Theory]
    [InlineData("{")]
    [InlineData("{ \"include\": [\"**/*.cs\"], \"unknown\": true }")]
    [InlineData("{ \"include\": [] }")]
    [InlineData("{ \"include\": [\"**/*.cs\"], \"rules\": { \"Z999\": { \"enabled\": true } } }")]
    public void Invalid_configuration_returns_exit_two(string json)
    {
        using var workspace = new TestWorkspace();
        workspace.Write(".udonlint.json", json);
        Assert.Equal(2, ProgramEntryTests.Run([], workspace.Root).ExitCode);
    }

    [Fact]
    public void Missing_explicit_config_path_returns_exit_two()
    {
        using var workspace = new TestWorkspace();
        Assert.Equal(2, ProgramEntryTests.Run(["--config", "nope/.udonlint.json"], workspace.Root).ExitCode);
    }

    [Fact]
    public void Zero_match_glob_returns_exit_two()
    {
        using var workspace = new TestWorkspace();
        workspace.Write(".udonlint.json", "{ \"include\": [\"Missing/**/*.cs\"] }");
        Assert.Equal(2, ProgramEntryTests.Run([], workspace.Root).ExitCode);
    }

    [Fact]
    public void Exclude_wins_and_direct_excluded_file_is_out_of_scope()
    {
        using var workspace = new TestWorkspace();
        workspace.Write(".udonlint.json", "{ \"include\": [\"Assets/**/*.cs\"], \"exclude\": [\"**/Generated/**\"] }");
        workspace.Write("Assets/Generated/Test.cs", "public class Test { }");
        var run = ProgramEntryTests.Run(["Assets/Generated/Test.cs"], workspace.Root);
        Assert.Equal(2, run.ExitCode);
        Assert.Contains("범위 밖", run.Stdout, StringComparison.Ordinal);
    }

    [Fact]
    public void Matcher_is_case_insensitive_and_paths_are_relative_to_config_directory()
    {
        using var workspace = new TestWorkspace();
        workspace.Write(".udonlint.json", "{ \"include\": [\"assets/**/*.cs\"] }");
        workspace.Write("Assets/Scripts/Test.CS", "public class Test { }");
        Assert.Equal(0, ProgramEntryTests.Run(["--format=json"], workspace.Root).ExitCode);
    }

    [Fact]
    public void Explicit_config_directory_is_the_project_and_glob_root()
    {
        using var workspace = new TestWorkspace();
        workspace.Write("Project/.udonlint.json", "{ \"include\": [\"Assets/**/*.cs\"] }");
        workspace.Write("Project/Assets/Test.cs", "public class Test { [UdonSynced] public int score; }");
        var run = ProgramEntryTests.Run(["--format=json", "--config", "Project/.udonlint.json"], workspace.Root);
        Assert.Equal(0, run.ExitCode);
        Assert.Contains("Assets/Test.cs", run.Stdout, StringComparison.Ordinal);
    }

    [Fact]
    public void Broken_config_with_missing_direct_file_returns_exit_three()
    {
        using var workspace = new TestWorkspace();
        workspace.Write(".udonlint.json", "{");
        Assert.Equal(3, ProgramEntryTests.Run(["--config", ".udonlint.json", "missing.cs"], workspace.Root).ExitCode);
    }

    [Fact]
    public void Broken_config_with_existing_direct_file_returns_exit_two()
    {
        using var workspace = new TestWorkspace();
        workspace.Write(".udonlint.json", "{");
        workspace.Write("Clean.cs", "public class Clean { }\n");
        Assert.Equal(2, ProgramEntryTests.Run(["--config", ".udonlint.json", "Clean.cs"], workspace.Root).ExitCode);
    }

    [Fact]
    public void Selection_error_does_not_hide_later_file_error()
    {
        using var workspace = new TestWorkspace();
        workspace.Write(".udonlint.json", "{ \"include\": [\"**/*.cs\"], \"exclude\": [\"Generated/**\"] }");
        workspace.Write("Generated/Skip.cs", "public class Skip { }\n");
        workspace.Write("Broken.cs", "public class {\n");
        var run = ProgramEntryTests.Run(["--format=json", "Generated/Skip.cs", "Broken.cs"], workspace.Root);
        Assert.Equal(3, run.ExitCode);
        using var document = System.Text.Json.JsonDocument.Parse(run.Stdout);
        var kinds = document.RootElement.GetProperty("errors").EnumerateArray()
            .Select(error => error.GetProperty("kind").GetString()).ToArray();
        Assert.Contains("config", kinds);
        Assert.Contains("file", kinds);
    }

    [Fact]
    public void Rule_can_be_disabled_by_configuration_for_direct_file()
    {
        using var workspace = new TestWorkspace();
        workspace.Write(".udonlint.json", "{ \"include\": [\"**/*.cs\"], \"rules\": { \"C001\": { \"enabled\": false } } }");
        workspace.Write("Issue.cs", "public class Issue { [UdonSynced] public int score; }");
        var run = ProgramEntryTests.Run(["--strict", "Issue.cs"], workspace.Root);
        Assert.Equal(0, run.ExitCode);
    }
}
