using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using UdonLint.Pipeline;
using Diagnostic = UdonLint.Pipeline.Diagnostic;
using UdonLint.Rules;

namespace UdonLint.Suppression;

public sealed record SuppressionParseResult(
    IReadOnlyList<SuppressionDirective> Directives,
    IReadOnlyList<Diagnostic> Diagnostics);

public static partial class SuppressionParser
{
    [GeneratedRegex(@"^//\s*udonlint:\s*disable-next-line\s+(?<ids>[A-Za-z0-9_-]+(?:\s*,\s*[A-Za-z0-9_-]+)*)\s*(?:--\s*(?<reason>.*?))?\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex DirectiveRegex();

    public static SuppressionParseResult Parse(string path, SyntaxTree tree)
    {
        var root = tree.GetRoot();
        var directives = new List<SuppressionDirective>();
        var diagnostics = new List<Diagnostic>();

        foreach (var trivia in root.DescendantTrivia(descendIntoTrivia: true))
        {
            if (!trivia.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.SingleLineCommentTrivia)) continue;
            var match = DirectiveRegex().Match(trivia.ToString());
            if (!match.Success) continue;

            var ids = match.Groups["ids"].Value
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var reason = match.Groups["reason"].Success
                ? match.Groups["reason"].Value.Trim()
                : null;
            if (string.IsNullOrWhiteSpace(reason)) reason = null;
            var unknownIds = ids.Where(id => !RuleRegistry.KnownIds.Contains(id)).ToArray();
            var lineSpan = tree.GetLineSpan(trivia.Span);
            var target = FindTargetSpan(root, trivia.Span.End);
            var directive = new SuppressionDirective(
                ids, reason,
                lineSpan.StartLinePosition.Line + 1,
                lineSpan.StartLinePosition.Character + 1,
                target, unknownIds.Length == 0 && target is not null);
            directives.Add(directive);

            if (reason is null)
            {
                diagnostics.Add(DiagnosticFactory.Create(
                    RuleDescriptors.MissingSuppressionReason,
                    path, tree, trivia.Span.Start));
            }
            if (unknownIds.Length > 0)
            {
                diagnostics.Add(DiagnosticFactory.Create(
                    RuleDescriptors.UnknownSuppressionRule(unknownIds),
                    path, tree, trivia.Span.Start));
            }
            else if (target is null)
            {
                diagnostics.Add(DiagnosticFactory.Create(
                    RuleDescriptors.SuppressionWithoutTarget,
                    path, tree, trivia.Span.Start));
            }
        }

        var filteredMeta = diagnostics.Where(diagnostic =>
            !IsMetaSuppressed(diagnostic, directives)).ToArray();
        return new SuppressionParseResult(directives, filteredMeta);
    }

    public static bool IsSuppressed(
        Diagnostic diagnostic,
        IReadOnlyList<SuppressionDirective> directives,
        SyntaxTree tree)
    {
        if (diagnostic.RuleId is "M001" or "M002")
        {
            return IsMetaSuppressed(diagnostic, directives);
        }

        var lines = tree.GetText().Lines;
        var lineIndex = diagnostic.Location.Line - 1;
        if ((uint)lineIndex >= (uint)lines.Count) return false;
        var line = lines[lineIndex];
        var offset = Math.Min(line.End, line.Start + diagnostic.Location.Column - 1);
        return directives.Any(directive =>
            directive.IsValid &&
            directive.TargetSpan is { } target &&
            directive.RuleIds.Contains(diagnostic.RuleId, StringComparer.Ordinal) &&
            target.Contains(offset));
    }

    private static bool IsMetaSuppressed(
        Diagnostic diagnostic,
        IReadOnlyList<SuppressionDirective> directives)
    {
        var current = directives.FirstOrDefault(directive =>
            directive.Line == diagnostic.Location.Line &&
            directive.Column == diagnostic.Location.Column);
        if (current?.TargetSpan is not { } currentTarget) return false;
        return directives.Any(suppressor =>
            !ReferenceEquals(suppressor, current) &&
            suppressor.Line < current.Line &&
            suppressor.IsValid &&
            suppressor.TargetSpan == currentTarget &&
            suppressor.RuleIds.Contains(diagnostic.RuleId, StringComparer.Ordinal));
    }

    // 억제 대상은 "다음 non-trivia 토큰의 최근접 문장 또는 필드 선언"으로 제한한다.
    // 클래스·메서드·로컬 함수 선언을 대상으로 허용하면 주석 한 줄이 선언 전체의
    // 진단을 가리는 게이트 우회가 되므로 (7절: 블록 단위 억제 금지) 대상에서 제외한다.
    // 제어문(if/for/...)은 내장 본문 시작 전까지만 유효 범위로 삼고, 유효 범위가
    // 주석보다 앞에서 시작하면(블록 닫는 괄호 앞 주석 → 조상 헤더로 소급) 무효 처리한다.
    private static TextSpan? FindTargetSpan(SyntaxNode root, int afterComment)
    {
        var token = root.DescendantTokens()
            .FirstOrDefault(candidate => candidate.SpanStart >= afterComment);
        if (token == default) return null;

        SyntaxNode? target;
        if (token.Parent is ElseClauseSyntax elseClause)
        {
            // else 위 지시문의 대상은 else의 내장 문장(else if의 조건 헤더 등)이다 —
            // 조상 탐색에 맡기면 이미 지나간 바깥 if 헤더를 잡는다.
            target = elseClause.Statement is BlockSyntax ? null : elseClause.Statement;
        }
        else
        {
            target = token.Parent?.AncestorsAndSelf().FirstOrDefault(node =>
                node is BaseFieldDeclarationSyntax ||
                (node is StatementSyntax && node is not BlockSyntax && node is not LocalFunctionStatementSyntax));
        }
        if (target is null) return null;
        var span = EffectiveSpan(target);
        return span is null || span.Value.Start < afterComment ? null : span;
    }

    private static TextSpan? EffectiveSpan(SyntaxNode target)
    {
        // try/checked/unsafe는 헤더가 키워드뿐이라 억제 가능한 식이 존재할 수 없다 —
        // 유효한 척하는 무효 지시문 대신 무대상(M002)으로 처리한다.
        // 라벨 문은 라벨이 아니라 내장 문장이 실제 억제 대상이다.
        if (target is CheckedStatementSyntax or UnsafeStatementSyntax or TryStatementSyntax) return null;
        if (target is LabeledStatementSyntax labeled)
        {
            return labeled.Statement is BlockSyntax ? null : EffectiveSpan(labeled.Statement);
        }

        var embedded = target switch
        {
            IfStatementSyntax statement => statement.Statement,
            ForStatementSyntax statement => statement.Statement,
            CommonForEachStatementSyntax statement => statement.Statement,
            WhileStatementSyntax statement => statement.Statement,
            DoStatementSyntax statement => statement.Statement,
            UsingStatementSyntax statement => statement.Statement,
            LockStatementSyntax statement => statement.Statement,
            FixedStatementSyntax statement => statement.Statement,
            SwitchStatementSyntax statement => statement.Sections.FirstOrDefault() as SyntaxNode,
            _ => null,
        };
        var span = embedded is null
            ? target.Span
            : TextSpan.FromBounds(target.SpanStart, embedded.SpanStart);

        // 문장 하나에 멀티라인 람다 블록을 실으면 지시문 하나가 블록 전체를 억제하는
        // 우회가 되므로, 익명 함수의 블록 본문 시작에서 유효 범위를 자른다.
        // (식 본문 람다 한 줄은 정당한 next-line 대상이라 그대로 둔다.)
        var lambdaBlock = target.DescendantNodes()
            .OfType<AnonymousFunctionExpressionSyntax>()
            .Select(function => function.Body).OfType<BlockSyntax>()
            .Where(block => block.SpanStart >= span.Start && block.SpanStart < span.End)
            .OrderBy(block => block.SpanStart).FirstOrDefault();
        return lambdaBlock is null ? span : TextSpan.FromBounds(span.Start, lambdaBlock.SpanStart);
    }
}
