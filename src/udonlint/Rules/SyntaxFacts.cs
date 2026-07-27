using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace UdonLint.Rules;

internal static class SyntaxFacts
{
    public static bool HasAttribute(SyntaxList<AttributeListSyntax> lists, string expectedName) =>
        lists.SelectMany(list => list.Attributes).Any(attribute => AttributeName(attribute) == expectedName);

    public static string AttributeName(AttributeSyntax attribute)
    {
        var name = attribute.Name switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
            _ => attribute.Name.ToString().Split('.').Last(),
        };
        return name.EndsWith("Attribute", StringComparison.Ordinal)
            ? name[..^"Attribute".Length]
            : name;
    }

    public static string? SyncMode(ClassDeclarationSyntax declaration)
    {
        var attribute = declaration.AttributeLists.SelectMany(list => list.Attributes)
            .FirstOrDefault(item => AttributeName(item) == "UdonBehaviourSyncMode");
        if (attribute?.ArgumentList?.Arguments.FirstOrDefault()?.Expression is not { } expression) return null;
        return expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()
            .LastOrDefault()?.Identifier.ValueText;
    }

    public static bool IsSynced(FieldDeclarationSyntax field) => HasAttribute(field.AttributeLists, "UdonSynced");

    public static bool IsFrameCallback(string methodName) =>
        methodName is "Update" or "LateUpdate" or "FixedUpdate";

    public static string? InvocationName(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        _ => null,
    };

    public static bool IsArrayOrString(TypeSyntax type) =>
        type is ArrayTypeSyntax ||
        type is PredefinedTypeSyntax predefined && predefined.Keyword.IsKind(SyntaxKind.StringKeyword) ||
        type is IdentifierNameSyntax identifier && identifier.Identifier.ValueText == "String" ||
        type is QualifiedNameSyntax qualified && qualified.Right.Identifier.ValueText == "String" ||
        type.ToString().EndsWith("[]", StringComparison.Ordinal);
}
