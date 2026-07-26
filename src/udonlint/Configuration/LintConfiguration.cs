namespace UdonLint.Configuration;

public sealed record LintConfiguration(
    string ProjectRoot,
    IReadOnlyList<string> Include,
    IReadOnlyList<string> Exclude,
    IReadOnlyDictionary<string, bool> Rules)
{
    public bool IsRuleEnabled(string ruleId) =>
        !Rules.TryGetValue(ruleId, out var enabled) || enabled;
}
