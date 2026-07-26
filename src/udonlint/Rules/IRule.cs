using UdonLint.Pipeline;

namespace UdonLint.Rules;

public interface IRule
{
    IReadOnlyList<Diagnostic> Analyze(RuleContext context);
}
