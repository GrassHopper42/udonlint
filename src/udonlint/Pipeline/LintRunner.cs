using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using UdonLint.Configuration;
using UdonLint.Rules;
using UdonLint.Suppression;

namespace UdonLint.Pipeline;

public sealed class LintRunner
{
    public LintResult Run(LintRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            var workingDirectory = Path.GetFullPath(request.WorkingDirectory);
            var configLoad = ConfigLoader.Load(workingDirectory, request.ConfigPath);
            if (configLoad.Error is not null)
            {
                // 설정이 깨져도 직접 지정 파일의 부재는 확인한다 — 없는 파일(FileError,
                // exit 3)이 설정 오류(exit 2)에 가려지면 3>2 우선순위 계약이 깨진다.
                var configErrors = new List<LintError> { configLoad.Error };
                foreach (var file in request.Files)
                {
                    if (!File.Exists(Path.GetFullPath(file, workingDirectory)))
                        configErrors.Add(new FileError(PathUtil.Normalize(file), "파일을 찾을 수 없습니다."));
                }
                return new LintResult([], SortErrors(configErrors), []);
            }

            var selection = FileSelector.Select(workingDirectory, configLoad.Configuration, request.Files);
            var diagnostics = new List<Diagnostic>();
            // 선택 단계 오류가 있어도 선택된 나머지 파일은 끝까지 분석한다 —
            // 조기 반환하면 뒤 파일의 FileError(exit 3)가 ConfigError(exit 2)에 가려져
            // 3>2 우선순위 계약이 실효를 잃는다.
            var errors = new List<LintError>(selection.Errors);
            var suppressions = new List<SuppressionRecord>();
            foreach (var file in selection.Files)
            {
                AnalyzeFile(file, selection.ProjectRoot, configLoad.Configuration, diagnostics, errors, suppressions);
            }

            return new LintResult(
                SortDiagnostics(diagnostics),
                SortErrors(errors),
                suppressions.OrderBy(item => item.Path, StringComparer.Ordinal)
                    .ThenBy(item => item.Line).ThenBy(item => string.Join(",", item.RuleIds), StringComparer.Ordinal).ToArray());
        }
        catch (Exception exception)
        {
            return new LintResult([], [new InternalError($"예기치 않은 내부 오류: {exception.Message}")], []);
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
        var relativePath = PathUtil.Normalize(Path.GetRelativePath(projectRoot, fullPath));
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

        diagnostics.AddRange(suppressionResult.Diagnostics
            .Where(item => configuration?.IsRuleEnabled(item.RuleId) is not false));

        var context = new RuleContext(relativePath, tree);
        foreach (var rule in RuleRegistry.Rules)
        {
            if (configuration?.IsRuleEnabled(rule.Id) is false) continue;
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
}
