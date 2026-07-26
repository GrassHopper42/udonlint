using UdonLint.Output;
using UdonLint.Pipeline;
using VerifyXunit;

namespace UdonLint.Tests;

public sealed class JsonFormatterTests
{
    [Fact]
    public Task Json_contract()
    {
        var diagnostic = new Diagnostic(
            "C001", "example", DiagnosticSeverity.Error,
            new SourceLocation("Assets/한글.cs", 2, 5),
            "구체적인 설명", "구체적인 수정", FixConfidence.Certain);
        var result = new LintResult([diagnostic], [], [], "ignored");
        return Verifier.Verify(JsonFormatter.Format(result));
    }
}
