using System.Text.RegularExpressions;
using UdonLint.Pipeline;

namespace UdonLint.Tests.Fixtures;

internal sealed record ExpectedDiagnostic(string RuleId, DiagnosticSeverity Severity, int Line);

internal static partial class ExpectMarkerParser
{
    [GeneratedRegex(@"//\s*expect:\s*(?<id>[A-Z]\d{3})\s+(?<severity>error|warning|info)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex MarkerRegex();

    public static IReadOnlyList<ExpectedDiagnostic> Parse(string source)
    {
        var lines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var expected = new List<ExpectedDiagnostic>();
        for (var index = 0; index < lines.Length; index++)
        {
            var match = MarkerRegex().Match(lines[index]);
            if (!match.Success) continue;
            var ruleId = match.Groups["id"].Value;
            var line = index + 1;
            if (ruleId is "M001" or "M002" && index > 0 && lines[index - 1].Contains("udonlint: disable-next-line", StringComparison.Ordinal))
                line = index;
            expected.Add(new ExpectedDiagnostic(
                ruleId, Enum.Parse<DiagnosticSeverity>(match.Groups["severity"].Value, ignoreCase: true), line));
        }
        return expected;
    }
}
