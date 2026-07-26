using Microsoft.CodeAnalysis.Text;

namespace UdonLint.Suppression;

public sealed record SuppressionDirective(
    IReadOnlyList<string> RuleIds,
    string? Reason,
    int Line,
    int Column,
    TextSpan CommentSpan,
    TextSpan? TargetSpan,
    bool IsValid);

public sealed record SuppressionRecord(
    string Path,
    int Line,
    IReadOnlyList<string> RuleIds,
    string? Reason,
    bool IsValid);
