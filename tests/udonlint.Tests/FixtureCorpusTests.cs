using UdonLint.Pipeline;

namespace UdonLint.Tests.Fixtures;

public sealed class FixtureCorpusTests
{
    public static IEnumerable<object[]> Fixtures()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "Fixtures");
        return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.EndsWith("ExpectMarkerParser.cs", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(path => new object[] { path });
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Fixture_matches_trailing_expect_markers(string fixturePath)
    {
        var source = File.ReadAllText(fixturePath);
        var expected = ExpectMarkerParser.Parse(source)
            .OrderBy(item => item.Line).ThenBy(item => item.RuleId, StringComparer.Ordinal).ThenBy(item => item.Severity).ToArray();
        var result = new LintRunner().Run(new LintRequest(
            Path.GetDirectoryName(fixturePath)!, null, [fixturePath]));
        Assert.Empty(result.Errors);
        var actual = result.Diagnostics
            .Select(item => new ExpectedDiagnostic(item.RuleId, item.Severity, item.Location.Line))
            .OrderBy(item => item.Line).ThenBy(item => item.RuleId, StringComparer.Ordinal).ThenBy(item => item.Severity).ToArray();
        Assert.Equal(expected, actual);
    }
}
