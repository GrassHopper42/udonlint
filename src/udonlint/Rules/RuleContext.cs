using Microsoft.CodeAnalysis;
using UdonLint.Suppression;

namespace UdonLint.Rules;

public sealed record RuleContext(
    string FilePath,
    SyntaxTree SyntaxTree,
    IReadOnlyList<SuppressionDirective> Suppressions);
