using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using UdonLint.Pipeline;
using Diagnostic = UdonLint.Pipeline.Diagnostic;

namespace UdonLint.Rules;

public sealed class C001Rule : IRule
{
    public string Id => "C001";

    public IReadOnlyList<Diagnostic> Analyze(RuleContext context)
    {
        var root = context.SyntaxTree.GetRoot();
        var diagnostics = new List<Diagnostic>();
        // 같은 파일의 동명 partial 클래스는 속성과 필드가 선언 단위로 흩어질 수 있으므로
        // (한쪽에 [UdonBehaviourSyncMode], 다른 쪽에 synced 필드) 병합해서 판정한다.
        var groups = root.DescendantNodes().OfType<ClassDeclarationSyntax>()
            .GroupBy(FullName, StringComparer.Ordinal);
        foreach (var group in groups)
        {
            AnalyzeClassGroup(context, group.ToArray(), diagnostics);
        }
        return diagnostics;
    }

    private static string FullName(ClassDeclarationSyntax declaration)
    {
        var names = new Stack<string>();
        names.Push(TypeKey(declaration));
        foreach (var ancestor in declaration.Ancestors())
        {
            switch (ancestor)
            {
                case BaseNamespaceDeclarationSyntax ns: names.Push(NamespaceKey(ns.Name)); break;
                case TypeDeclarationSyntax type: names.Push(TypeKey(type)); break;
            }
        }
        return string.Join(".", names);
    }

    // arity를 키에 포함해 Foo와 Foo<T>가 한 그룹으로 병합되는 것을 막고,
    // 네임스페이스는 식별자 ValueText 기반이라 @Game과 Game이 같은 키가 된다.
    private static string TypeKey(TypeDeclarationSyntax type) =>
        $"{type.Identifier.ValueText}`{type.TypeParameterList?.Parameters.Count ?? 0}";

    private static string NamespaceKey(NameSyntax name) => name switch
    {
        QualifiedNameSyntax qualified => $"{NamespaceKey(qualified.Left)}.{qualified.Right.Identifier.ValueText}",
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        _ => name.ToString(),
    };

    private static void AnalyzeClassGroup(
        RuleContext context,
        IReadOnlyList<ClassDeclarationSyntax> declarations,
        List<Diagnostic> diagnostics)
    {
        var fields = declarations
            .SelectMany(declaration => declaration.Members.OfType<FieldDeclarationSyntax>())
            .Where(SyntaxFacts.IsSynced).ToArray();
        var mode = declarations.Select(SyntaxFacts.SyncMode).FirstOrDefault(value => value is not null);

        if (mode == "Continuous")
        {
            foreach (var invocation in declarations
                         .SelectMany(DescendantsInClass<InvocationExpressionSyntax>)
                         .Where(IsOwnRequestSerialization))
            {
                diagnostics.Add(DiagnosticFactory.Create(
                    RuleDescriptors.ContinuousSerializationRequest, context.FilePath, context.SyntaxTree, invocation.Expression.SpanStart));
            }
        }

        if (fields.Length == 0) return;
        if (mode is null)
        {
            foreach (var variable in fields.SelectMany(field => field.Declaration.Variables))
            {
                diagnostics.Add(DiagnosticFactory.Create(
                    RuleDescriptors.ImplicitSyncMode, context.FilePath, context.SyntaxTree, variable.Identifier.SpanStart));
            }
            return;
        }

        if (mode is "None" or "NoVariableSync")
        {
            foreach (var variable in fields.SelectMany(field => field.Declaration.Variables))
            {
                diagnostics.Add(DiagnosticFactory.Create(
                    RuleDescriptors.DisabledModeWithSyncedField, context.FilePath, context.SyntaxTree, variable.Identifier.SpanStart));
            }
            return;
        }

        if (mode != "Continuous") return;

        foreach (var field in fields.Where(field => SyntaxFacts.IsArrayOrString(field.Declaration.Type)))
        {
            foreach (var variable in field.Declaration.Variables)
            {
                diagnostics.Add(DiagnosticFactory.Create(
                    RuleDescriptors.ContinuousUnsupportedType, context.FilePath, context.SyntaxTree, variable.Identifier.SpanStart));
            }
        }

        foreach (var field in fields.Where(field => !SyntaxFacts.IsArrayOrString(field.Declaration.Type)))
        {
            foreach (var variable in field.Declaration.Variables)
            {
                if (IsSparseEventUpdated(declarations, variable.Identifier.ValueText))
                {
                    diagnostics.Add(DiagnosticFactory.Create(
                        RuleDescriptors.SparseContinuousUpdates, context.FilePath, context.SyntaxTree, variable.Identifier.SpanStart));
                }
            }
        }
    }

    private static IEnumerable<T> DescendantsInClass<T>(ClassDeclarationSyntax declaration) where T : SyntaxNode =>
        declaration.DescendantNodes().OfType<T>().Where(node =>
            node.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault() == declaration);

    // 다른 behaviour를 대상으로 한 target.RequestSerialization()은 대상의 sync 모드 문제이므로
    // 이 클래스의 Continuous 모드와 모순이 아니다 (매니저 패턴 — SPEC C002 참조).
    // 자기 자신에 대한 호출(bare 또는 this.)만 ③으로 판정한다.
    private static bool IsOwnRequestSerialization(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText == "RequestSerialization",
        MemberAccessExpressionSyntax member =>
            member.Name.Identifier.ValueText == "RequestSerialization" &&
            member.Expression is ThisExpressionSyntax or BaseExpressionSyntax,
        _ => false,
    };

    private static bool IsSparseEventUpdated(IReadOnlyList<ClassDeclarationSyntax> declarations, string fieldName)
    {
        var writes = new List<SyntaxNode>();
        foreach (var declaration in declarations)
        {
            foreach (var assignment in DescendantsInClass<AssignmentExpressionSyntax>(declaration))
            {
                if (ReferencesField(assignment.Left, fieldName, assignment)) writes.Add(assignment);
            }
            foreach (var unary in DescendantsInClass<PrefixUnaryExpressionSyntax>(declaration)
                         .Where(item => item.IsKind(SyntaxKind.PreIncrementExpression) || item.IsKind(SyntaxKind.PreDecrementExpression)))
            {
                if (ReferencesField(unary.Operand, fieldName, unary)) writes.Add(unary);
            }
            foreach (var unary in DescendantsInClass<PostfixUnaryExpressionSyntax>(declaration)
                         .Where(item => item.IsKind(SyntaxKind.PostIncrementExpression) || item.IsKind(SyntaxKind.PostDecrementExpression)))
            {
                if (ReferencesField(unary.Operand, fieldName, unary)) writes.Add(unary);
            }
        }

        if (writes.Count == 0) return false;
        foreach (var write in writes)
        {
            var method = write.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
            if (method is null) return false;
            if (SyntaxFacts.IsFrameCallback(method.Identifier.ValueText)) return false;
            if (write.Ancestors().Any(node => node is ForStatementSyntax or ForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax))
                return false;
        }
        return true;
    }

    private static bool ReferencesField(ExpressionSyntax expression, string fieldName, SyntaxNode useSite)
    {
        if (expression is MemberAccessExpressionSyntax member)
        {
            return member.Name.Identifier.ValueText == fieldName && member.Expression is ThisExpressionSyntax;
        }
        if (expression is not IdentifierNameSyntax identifier || identifier.Identifier.ValueText != fieldName) return false;
        var method = useSite.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
        if (method is null) return true;
        var shadowed = method.ParameterList.Parameters.Any(parameter => parameter.Identifier.ValueText == fieldName) ||
            method.DescendantNodes().OfType<VariableDeclaratorSyntax>()
                .Any(variable => variable.Identifier.ValueText == fieldName && variable.SpanStart < useSite.SpanStart);
        return !shadowed;
    }
}
