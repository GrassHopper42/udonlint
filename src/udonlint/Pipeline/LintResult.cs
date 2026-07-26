using UdonLint.Suppression;

namespace UdonLint.Pipeline;

public sealed record LintResult(
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyList<LintError> Errors,
    IReadOnlyList<SuppressionRecord> Suppressions,
    string ProjectRoot)
{
    public static LintResult Empty(string projectRoot) => new([], [], [], projectRoot);
}
