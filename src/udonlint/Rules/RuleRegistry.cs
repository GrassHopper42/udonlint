namespace UdonLint.Rules;

public static class RuleRegistry
{
    public static readonly IRule[] Rules = [new C001Rule(), new P001Rule()];

    // M 계열은 억제 계층이 직접 발행하므로 IRule 인스턴스가 없다.
    public static readonly string[] MetaRuleIds = ["M001", "M002"];

    public static readonly IReadOnlySet<string> KnownIds =
        Rules.Select(rule => rule.Id).Concat(MetaRuleIds).ToHashSet(StringComparer.Ordinal);

    public static string KnownIdList => string.Join(", ", KnownIds.Order(StringComparer.Ordinal));
}
