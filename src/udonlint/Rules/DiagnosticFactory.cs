using Microsoft.CodeAnalysis;
using UdonLint.Pipeline;
using Diagnostic = UdonLint.Pipeline.Diagnostic;

namespace UdonLint.Rules;

public static class DiagnosticFactory
{
    public static Diagnostic Create(
        RuleDescriptor descriptor,
        string path,
        SyntaxTree tree,
        int position)
    {
        var line = tree.GetLineSpan(new Microsoft.CodeAnalysis.Text.TextSpan(position, 0))
            .StartLinePosition;
        return new Diagnostic(
            descriptor.RuleId, descriptor.SubPattern, descriptor.Severity,
            new SourceLocation(path, line.Line + 1, line.Character + 1),
            descriptor.Explanation, descriptor.SuggestedFix, descriptor.FixConfidence);
    }
}
