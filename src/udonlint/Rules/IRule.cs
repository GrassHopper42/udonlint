using UdonLint.Pipeline;

namespace UdonLint.Rules;

public interface IRule
{
    string Id { get; }

    IReadOnlyList<Diagnostic> Analyze(RuleContext context);
}
