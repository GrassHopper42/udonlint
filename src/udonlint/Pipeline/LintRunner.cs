using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using UdonLint.Configuration;
using UdonLint.Rules;
using UdonLint.Suppression;

namespace UdonLint.Pipeline;

public sealed class LintRunner
{
    private static readonly IRule[] Rules = [new C001Rule(), new P001Rule()];

    public LintResult Run(LintRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var workingDirectory = Path.GetFullPath(request.WorkingDirectory);
        try
        {
            var configLoad = ConfigLoader.Load(workingDirectory, request.ConfigPath);
            if (configLoad.Error is not null)
            {
                return new LintResult([], [configLoad.Error], [], workingDirectory);
            }

            var selection = FileSelector.Select(workingDirectory, configLoad.Configuration, request.Files);
            if (selection.Errors.Count > 0)
            {
                return new LintResult([], SortErrors(selection.Errors), [], selection.ProjectRoot);
            }

            var diagnostics = new List<Diagnostic>();
            var errors = new List<LintError>();
            var suppressions = new List<SuppressionRecord>();
            foreach (var file in selection.Files)
            {
                AnalyzeFile(file, selection.ProjectRoot, configLoad.Configuration, diagnostics, errors, suppressions);
            }

            return new LintResult(
                SortDiagnostics(diagnostics),
                SortErrors(errors),
                suppressions.OrderBy(item => item.Path, StringComparer.Ordinal)
                    .ThenBy(item => item.Line).ThenBy(item => string.Join(",", item.RuleIds), StringComparer.Ordinal).ToArray(),
                selection.ProjectRoot);
        }
        catch (Exception exception)
        {
            return new LintResult([], [new InternalError($"예기치 않은 내부 오류: {exception.Message}")], [], workingDirectory);
        }
    }

    private static void AnalyzeFile(
        string fullPath,
        string projectRoot,
        LintConfiguration? configuration,
        List<Diagnostic> diagnostics,
        List<LintError> errors,
        List<SuppressionRecord> suppressionRecords)
    {
        var relativePath = Normalize(Path.GetRelativePath(projectRoot, fullPath));
        SyntaxTree tree;
        try
        {
            var bytes = File.ReadAllBytes(fullPath);
            var offset = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
            var source = new UTF8Encoding(false, true).GetString(bytes, offset, bytes.Length - offset);
            tree = CSharpSyntaxTree.ParseText(
                source,
                new CSharpParseOptions(LanguageVersion.Latest, DocumentationMode.Parse),
                relativePath, Encoding.UTF8);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            errors.Add(new FileError(relativePath, $"파일을 읽을 수 없습니다: {exception.Message}"));
            return;
        }

        var parseErrors = tree.GetDiagnostics().Where(item => item.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error).ToArray();
        if (parseErrors.Length > 0)
        {
            errors.Add(new FileError(relativePath, $"C# 구문을 파싱할 수 없습니다: {parseErrors[0].GetMessage()}"));
            return;
        }

        var suppressionResult = SuppressionParser.Parse(relativePath, tree);
        foreach (var directive in suppressionResult.Directives)
        {
            suppressionRecords.Add(new SuppressionRecord(relativePath, directive.Line, directive.RuleIds, directive.Reason, directive.IsValid));
        }

        if (configuration?.IsRuleEnabled("M001") is not false)
        {
            diagnostics.AddRange(suppressionResult.Diagnostics.Where(item => item.RuleId == "M001"));
        }
        if (configuration?.IsRuleEnabled("M002") is not false)
        {
            diagnostics.AddRange(suppressionResult.Diagnostics.Where(item => item.RuleId == "M002"));
        }

        var context = new RuleContext(relativePath, tree, suppressionResult.Directives);
        foreach (var rule in Rules)
        {
            var ruleId = rule is C001Rule ? "C001" : "P001";
            if (configuration?.IsRuleEnabled(ruleId) is false) continue;
            foreach (var diagnostic in rule.Analyze(context))
            {
                if (!SuppressionParser.IsSuppressed(diagnostic, suppressionResult.Directives, tree))
                    diagnostics.Add(diagnostic);
            }
        }
    }

    private static IReadOnlyList<LintError> SortErrors(IEnumerable<LintError> errors) =>
        errors.OrderBy(item => item switch { InternalError => 0, FileError => 1, ConfigError => 2, _ => 3 })
            .ThenBy(item => item.Message, StringComparer.Ordinal).ToArray();

    private static IReadOnlyList<Diagnostic> SortDiagnostics(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics.OrderBy(item => item.Location.Path, StringComparer.Ordinal)
            .ThenBy(item => item.Location.Line)
            .ThenBy(item => item.Location.Column)
            .ThenBy(item => item.RuleId, StringComparer.Ordinal)
            .ThenBy(item => item.SubPattern, StringComparer.Ordinal)
            .ToArray();

    private static string Normalize(string path) => path.Replace('\\', '/');
}
