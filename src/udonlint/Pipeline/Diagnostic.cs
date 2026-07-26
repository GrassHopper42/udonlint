namespace UdonLint.Pipeline;

public enum DiagnosticSeverity { Info = 0, Warning = 1, Error = 2 }
public enum FixConfidence { Certain, Suggestion }
public sealed record SourceLocation(string Path, int Line, int Column);
public sealed record Diagnostic(
    string RuleId,
    string SubPattern,
    DiagnosticSeverity Severity,
    SourceLocation Location,
    string Explanation,
    string SuggestedFix,
    FixConfidence FixConfidence);
