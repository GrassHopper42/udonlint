using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using UdonLint.Pipeline;
using Diagnostic = UdonLint.Pipeline.Diagnostic;
using UdonLint.Rules;

namespace UdonLint.Suppression;

public sealed record SuppressionParseResult(
    IReadOnlyList<SuppressionDirective> Directives,
    IReadOnlyList<Diagnostic> Diagnostics);

public static partial class SuppressionParser
{
    private static readonly HashSet<string> KnownRuleIds = new(StringComparer.Ordinal)
    {
        "C001", "P001", "M001", "M002",
    };

    [GeneratedRegex(@"^//\s*udonlint:\s*disable-next-line\s+(?<ids>[A-Za-z0-9_-]+(?:\s*,\s*[A-Za-z0-9_-]+)*)\s*(?:--\s*(?<reason>.*?))?\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectiveRegex();

    public static SuppressionParseResult Parse(string path, SyntaxTree tree)
    {
        var root = tree.GetRoot();
        var directives = new List<SuppressionDirective>();
        var diagnostics = new List<Diagnostic>();

        foreach (var trivia in root.DescendantTrivia(descendIntoTrivia: true))
        {
            if (!trivia.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.SingleLineCommentTrivia)) continue;
            var match = DirectiveRegex().Match(trivia.ToString());
            if (!match.Success) continue;

            var ids = match.Groups["ids"].Value
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var reason = match.Groups["reason"].Success
                ? match.Groups["reason"].Value.Trim()
                : null;
            if (string.IsNullOrWhiteSpace(reason)) reason = null;
            var unknownIds = ids.Where(id => !KnownRuleIds.Contains(id)).ToArray();
            var lineSpan = tree.GetLineSpan(trivia.Span);
            var target = FindTarget(root, trivia.Span.End);
            var directive = new SuppressionDirective(
                ids, reason,
                lineSpan.StartLinePosition.Line + 1,
                lineSpan.StartLinePosition.Character + 1,
                trivia.Span, target?.Span, unknownIds.Length == 0);
            directives.Add(directive);

            if (reason is null)
            {
                diagnostics.Add(DiagnosticFactory.Create(
                    RuleDescriptors.MissingSuppressionReason,
                    path, tree, trivia.Span.Start));
            }
            if (unknownIds.Length > 0)
            {
                diagnostics.Add(DiagnosticFactory.Create(
                    RuleDescriptors.UnknownSuppressionRule(unknownIds),
                    path, tree, trivia.Span.Start));
            }
        }

        var filteredMeta = diagnostics.Where(diagnostic =>
            !IsMetaSuppressed(diagnostic, directives, tree)).ToArray();
        return new SuppressionParseResult(directives, filteredMeta);
    }

    public static bool IsSuppressed(
        Diagnostic diagnostic,
        IReadOnlyList<SuppressionDirective> directives,
        SyntaxTree tree)
    {
        if (diagnostic.RuleId is "M001" or "M002")
        {
            return IsMetaSuppressed(diagnostic, directives, tree);
        }

        var lines = tree.GetText().Lines;
        var lineIndex = diagnostic.Location.Line - 1;
        if ((uint)lineIndex >= (uint)lines.Count) return false;
        var line = lines[lineIndex];
        var offset = Math.Min(line.End, line.Start + diagnostic.Location.Column - 1);
        return directives.Any(directive =>
            directive.IsValid &&
            directive.TargetSpan is { } target &&
            directive.RuleIds.Contains(diagnostic.RuleId, StringComparer.Ordinal) &&
            target.Contains(offset));
    }

    private static bool IsMetaSuppressed(
        Diagnostic diagnostic,
        IReadOnlyList<SuppressionDirective> directives,
        SyntaxTree tree)
    {
        var current = directives.FirstOrDefault(directive =>
            directive.Line == diagnostic.Location.Line &&
            directive.Column == diagnostic.Location.Column);
        if (current?.TargetSpan is not { } currentTarget) return false;
        return directives.Any(suppressor =>
            !ReferenceEquals(suppressor, current) &&
            suppressor.Line < current.Line &&
            suppressor.IsValid &&
            suppressor.TargetSpan == currentTarget &&
            suppressor.RuleIds.Contains(diagnostic.RuleId, StringComparer.Ordinal));
    }

    private static SyntaxNode? FindTarget(SyntaxNode root, int afterComment)
    {
        var token = root.DescendantTokens()
            .FirstOrDefault(candidate => candidate.SpanStart >= afterComment);
        if (token == default) return null;
        return token.Parent?.AncestorsAndSelf().FirstOrDefault(node =>
            node is StatementSyntax or MemberDeclarationSyntax);
    }
}
