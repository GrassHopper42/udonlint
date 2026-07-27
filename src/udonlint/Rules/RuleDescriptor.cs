using UdonLint.Pipeline;

namespace UdonLint.Rules;

public sealed record RuleDescriptor(
    string RuleId,
    string SubPattern,
    DiagnosticSeverity Severity,
    FixConfidence FixConfidence,
    string Explanation,
    string SuggestedFix);
