using UdonLint.Suppression;

namespace UdonLint.Pipeline;

public sealed record LintResult(
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyList<LintError> Errors,
    IReadOnlyList<SuppressionRecord> Suppressions)
{
    public static LintResult Empty() => new([], [], []);
}
