namespace UdonLint.Pipeline;

public sealed record LintRequest(
    string WorkingDirectory,
    string? ConfigPath,
    IReadOnlyList<string> Files);
