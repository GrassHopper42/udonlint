using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using UdonLint.Pipeline;
using Diagnostic = UdonLint.Pipeline.Diagnostic;

namespace UdonLint.Rules;

public sealed class C001Rule : IRule
{
    public IReadOnlyList<Diagnostic> Analyze(RuleContext context)
    {
        var root = context.SyntaxTree.GetRoot();
        var diagnostics = new List<Diagnostic>();
        foreach (var declaration in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
        {
            AnalyzeClass(context, declaration, diagnostics);
        }
        return diagnostics;
    }

    private static void AnalyzeClass(
        RuleContext context,
        ClassDeclarationSyntax declaration,
        List<Diagnostic> diagnostics)
    {
        var fields = declaration.Members.OfType<FieldDeclarationSyntax>()
            .Where(SyntaxFacts.IsSynced).ToArray();
        var mode = SyntaxFacts.SyncMode(declaration);

        if (mode == "Continuous")
        {
            foreach (var invocation in DescendantsInClass<InvocationExpressionSyntax>(declaration).Where(IsRequestSerialization))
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
                if (IsSparseEventUpdated(declaration, variable.Identifier.ValueText))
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

    private static bool IsRequestSerialization(InvocationExpressionSyntax invocation) =>
        InvocationName(invocation.Expression) == "RequestSerialization";

    private static string? InvocationName(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        _ => null,
    };

    private static bool IsSparseEventUpdated(ClassDeclarationSyntax declaration, string fieldName)
    {
        var writes = new List<SyntaxNode>();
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

        if (writes.Count == 0) return false;
        foreach (var write in writes)
        {
            var method = write.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
            if (method is null) return false;
            if (method.Identifier.ValueText is "Update" or "LateUpdate" or "FixedUpdate") return false;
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
