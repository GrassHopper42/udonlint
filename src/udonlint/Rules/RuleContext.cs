using Microsoft.CodeAnalysis;

namespace UdonLint.Rules;

public sealed record RuleContext(
    string FilePath,
    SyntaxTree SyntaxTree);
