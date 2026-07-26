using System.Text;
using UdonLint.Pipeline;

namespace UdonLint.Output;

public static class HumanFormatter
{
    private static readonly (char Prefix, string Name)[] Categories =
    [
        ('C', "Correctness"), ('N', "Network"), ('P', "Performance"), ('D', "Design"), ('M', "Meta"),
    ];

    public static string Format(LintResult result, bool useColor)
    {
        var builder = new StringBuilder();
        foreach (var (prefix, name) in Categories)
        {
            var diagnostics = result.Diagnostics.Where(item => item.RuleId[0] == prefix).ToArray();
            if (diagnostics.Length == 0) continue;
            builder.AppendLine(Color(name, "36", useColor));
            foreach (var diagnostic in diagnostics)
            {
                var severityColor = diagnostic.Severity switch
                {
                    DiagnosticSeverity.Error => "31",
                    DiagnosticSeverity.Warning => "33",
                    _ => "34",
                };
                builder.Append("  ").Append(diagnostic.Location.Path).Append(':')
                    .Append(diagnostic.Location.Line).Append(':').Append(diagnostic.Location.Column).Append(' ')
                    .Append(Color(diagnostic.Severity.ToString().ToLowerInvariant(), severityColor, useColor)).Append(' ')
                    .Append(diagnostic.RuleId).Append('/').Append(diagnostic.SubPattern).AppendLine();
                builder.Append("    ").AppendLine(diagnostic.Explanation);
                builder.Append("    수정: ").AppendLine(diagnostic.SuggestedFix);
            }
            builder.AppendLine();
        }

        foreach (var error in result.Errors) builder.Append("오류: ").AppendLine(error.Message);
        var errorCount = result.Diagnostics.Count(item => item.Severity == DiagnosticSeverity.Error);
        var warningCount = result.Diagnostics.Count(item => item.Severity == DiagnosticSeverity.Warning);
        var infoCount = result.Diagnostics.Count(item => item.Severity == DiagnosticSeverity.Info);
        builder.Append("요약: error ").Append(errorCount).Append(", warning ").Append(warningCount)
            .Append(", info ").Append(infoCount).AppendLine();
        return builder.ToString();
    }

    public static string FormatSuppressions(LintResult result)
    {
        var builder = new StringBuilder();
        foreach (var suppression in result.Suppressions)
        {
            builder.Append(suppression.Path).Append(':').Append(suppression.Line).Append(' ')
                .Append(string.Join(", ", suppression.RuleIds)).Append(" -- ")
                .AppendLine(suppression.Reason ?? "(사유 없음)");
        }
        if (result.Suppressions.Count == 0) builder.AppendLine("억제 없음");
        foreach (var error in result.Errors) builder.Append("오류: ").AppendLine(error.Message);
        return builder.ToString();
    }

    private static string Color(string value, string code, bool enabled) =>
        enabled ? $"\u001b[{code}m{value}\u001b[0m" : value;
}
