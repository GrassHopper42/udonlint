using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using UdonLint.Pipeline;
using Diagnostic = UdonLint.Pipeline.Diagnostic;

namespace UdonLint.Rules;

public sealed class P001Rule : IRule
{
    private static readonly HashSet<string> ExpensiveNames = new(StringComparer.Ordinal)
    {
        "GetComponent", "Find", "GetPlayerById",
    };

    public IReadOnlyList<Diagnostic> Analyze(RuleContext context)
    {
        var root = context.SyntaxTree.GetRoot();
        var diagnostics = new List<Diagnostic>();
        foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>()
                     .Where(method => method.Identifier.ValueText is "Update" or "LateUpdate" or "FixedUpdate"))
        {
            foreach (var invocation in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (invocation.Ancestors().TakeWhile(node => node != method)
                    .Any(node => node is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)) continue;
                var name = InvocationName(invocation.Expression);
                if (name is null || !ExpensiveNames.Contains(name)) continue;
                if (ResolvesToSameFileUserMethod(root, method, invocation, name)) continue;
                diagnostics.Add(DiagnosticFactory.Create(
                    RuleDescriptors.UpdateLookup, context.FilePath, context.SyntaxTree, invocation.Expression.SpanStart));
            }
        }
        return diagnostics;
    }

    private static string? InvocationName(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        _ => null,
    };

    private static bool ResolvesToSameFileUserMethod(
        SyntaxNode root,
        MethodDeclarationSyntax containingMethod,
        InvocationExpressionSyntax invocation,
        string name)
    {
        var containingClass = containingMethod.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault();
        if (containingClass is null) return false;
        bool Declares(ClassDeclarationSyntax type) =>
            type.Members.OfType<MethodDeclarationSyntax>().Any(method => method.Identifier.ValueText == name);

        if (invocation.Expression is IdentifierNameSyntax or GenericNameSyntax) return Declares(containingClass);
        if (invocation.Expression is not MemberAccessExpressionSyntax access) return false;
        if (access.Expression is ThisExpressionSyntax) return Declares(containingClass);

        var receiver = access.Expression as IdentifierNameSyntax;
        if (receiver is null) return false;
        var receiverName = receiver.Identifier.ValueText;
        if (receiverName == containingClass.Identifier.ValueText) return Declares(containingClass);

        var typeName = FindDeclaredType(containingMethod, containingClass, receiverName, invocation.SpanStart);
        if (typeName is null) return false;
        var targetClass = root.DescendantNodes().OfType<ClassDeclarationSyntax>()
            .FirstOrDefault(type => type.Identifier.ValueText == typeName);
        return targetClass is not null && Declares(targetClass);
    }

    private static string? FindDeclaredType(
        MethodDeclarationSyntax method,
        ClassDeclarationSyntax containingClass,
        string variableName,
        int beforePosition)
    {
        var parameter = method.ParameterList.Parameters
            .FirstOrDefault(item => item.Identifier.ValueText == variableName);
        if (parameter?.Type is not null) return SimpleTypeName(parameter.Type);

        var local = method.DescendantNodes().OfType<VariableDeclaratorSyntax>()
            .Where(item => item.Identifier.ValueText == variableName && item.SpanStart < beforePosition)
            .OrderByDescending(item => item.SpanStart).FirstOrDefault();
        if (local?.Parent?.Parent is VariableDeclarationSyntax localDeclaration) return SimpleTypeName(localDeclaration.Type);

        var field = containingClass.Members.OfType<FieldDeclarationSyntax>()
            .FirstOrDefault(item => item.Declaration.Variables.Any(variable => variable.Identifier.ValueText == variableName));
        return field is null ? null : SimpleTypeName(field.Declaration.Type);
    }

    private static string SimpleTypeName(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        _ => type.ToString().Split('.').Last(),
    };
}
