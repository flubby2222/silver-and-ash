using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

// Instrument <folder of a COPY of SilverAndAsh.Core> [plain]: rewrites every .cs file there so each method begins with
// `using var ... = AllocationProbe.Enter(id);`, and writes the list of names. With "plain" it writes only an empty list.
var folder = Path.GetFullPath(args[0]);
var names = new List<string>();
if (args.Length < 2 || args[1] != "plain")
{
    foreach (var file in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
    {
        var name = Path.GetRelativePath(folder, file).Replace('\\', '/');
        if (name.StartsWith("obj/", StringComparison.Ordinal) || name.StartsWith("bin/", StringComparison.Ordinal) || name == "AllocationProbe.cs")
        {
            continue;
        }

        var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.Preview));
        File.WriteAllText(file, new Measuring(name, tree, names).Visit(tree.GetRoot())!.ToFullString());
    }
}

var list = new StringBuilder("internal static class ProbeNames\n{\n    public static readonly string[] All =\n    [\n");
names.ForEach(name => list.Append("        \"").Append(name).Append("\",\n"));
File.WriteAllText(Path.Combine(folder, "ProbeNames.cs"), list.Append("    ];\n}\n").ToString());
Console.WriteLine($"{names.Count} methods measured");

/// <summary>Adds the measuring point. An iterator gets none (it runs in pieces): its bytes count for the method that walks it.</summary>
internal sealed class Measuring(string file, SyntaxTree tree, List<string> names) : CSharpSyntaxRewriter
{
    public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node)
    {
        var visited = (MethodDeclarationSyntax)base.VisitMethodDeclaration(node)!;
        return Body(node, node.Body, node.ExpressionBody, node.ReturnType, node.Modifiers, visited.Body, visited.ExpressionBody, node.Identifier.Text) is { } body
            ? visited.WithBody(body).WithExpressionBody(null).WithSemicolonToken(default)
            : visited;
    }

    public override SyntaxNode? VisitLocalFunctionStatement(LocalFunctionStatementSyntax node)
    {
        var visited = (LocalFunctionStatementSyntax)base.VisitLocalFunctionStatement(node)!;
        return Body(node, node.Body, node.ExpressionBody, node.ReturnType, node.Modifiers, visited.Body, visited.ExpressionBody, node.Identifier.Text) is { } body
            ? visited.WithBody(body).WithExpressionBody(null).WithSemicolonToken(default)
            : visited;
    }

    public override SyntaxNode? VisitConstructorDeclaration(ConstructorDeclarationSyntax node)
    {
        var visited = (ConstructorDeclarationSyntax)base.VisitConstructorDeclaration(node)!;
        return Body(node, node.Body, node.ExpressionBody, null, node.Modifiers, visited.Body, visited.ExpressionBody, "new") is { } body
            ? visited.WithBody(body).WithExpressionBody(null).WithSemicolonToken(default)
            : visited;
    }

    public override SyntaxNode? VisitAccessorDeclaration(AccessorDeclarationSyntax node)
    {
        var visited = (AccessorDeclarationSyntax)base.VisitAccessorDeclaration(node)!;
        var property = node.FirstAncestorOrSelf<BasePropertyDeclarationSyntax>();
        var type = node.Keyword.IsKind(SyntaxKind.GetKeyword) ? property?.Type : null;
        return Body(node, node.Body, node.ExpressionBody, type, node.Modifiers, visited.Body, visited.ExpressionBody, NameOf(property) + "." + node.Keyword.Text) is { } body
            ? visited.WithBody(body).WithExpressionBody(null).WithSemicolonToken(default)
            : visited;
    }

    public override SyntaxNode? VisitPropertyDeclaration(PropertyDeclarationSyntax node)
    {
        var visited = (PropertyDeclarationSyntax)base.VisitPropertyDeclaration(node)!;
        return Body(node, null, node.ExpressionBody, node.Type, node.Modifiers, null, visited.ExpressionBody, node.Identifier.Text) is { } body
            ? visited.WithExpressionBody(null).WithSemicolonToken(default).WithAccessorList(Getter(body)).WithTrailingTrivia(ElasticLineFeed)
            : visited;
    }

    public override SyntaxNode? VisitIndexerDeclaration(IndexerDeclarationSyntax node)
    {
        var visited = (IndexerDeclarationSyntax)base.VisitIndexerDeclaration(node)!;
        return Body(node, null, node.ExpressionBody, node.Type, node.Modifiers, null, visited.ExpressionBody, "this[]") is { } body
            ? visited.WithExpressionBody(null).WithSemicolonToken(default).WithAccessorList(Getter(body)).WithTrailingTrivia(ElasticLineFeed)
            : visited;
    }

    private static AccessorListSyntax Getter(BlockSyntax body) =>
        AccessorList(SingletonList(AccessorDeclaration(SyntaxKind.GetAccessorDeclaration).WithBody(body)));

    private static string NameOf(BasePropertyDeclarationSyntax? property) => property is PropertyDeclarationSyntax named ? named.Identifier.Text : "this[]";

    // The new body, or null if the method stays as it is: without a body, an iterator, async or returning a reference.
    private BlockSyntax? Body(
        SyntaxNode node, BlockSyntax? block, ArrowExpressionClauseSyntax? arrow, TypeSyntax? returns, SyntaxTokenList modifiers,
        BlockSyntax? newBlock, ArrowExpressionClauseSyntax? newArrow, string name)
    {
        if ((block is null && arrow is null) || returns is RefTypeSyntax || modifiers.Any(SyntaxKind.AsyncKeyword)
            || arrow?.Expression is RefExpressionSyntax || (block is not null && IsIterator(block)))
        {
            return null;
        }

        var point = ParseStatement($"using var __probe{names.Count} = global::AllocationProbe.Enter({names.Count});\n");
        var type = string.Join('.', node.Ancestors().OfType<BaseTypeDeclarationSyntax>().Reverse().Select(each => each.Identifier.Text));
        names.Add($"{type}.{name}\\t{file}:{tree.GetLineSpan(node.Span).StartLinePosition.Line + 1}");
        if (newBlock is not null)
        {
            return newBlock.WithStatements(newBlock.Statements.Insert(0, point));
        }

        var expression = newArrow!.Expression;
        StatementSyntax only = expression is ThrowExpressionSyntax thrown
            ? ThrowStatement(thrown.Expression.WithLeadingTrivia(Space))
            : returns is null || returns.ToString() == "void"
                ? ExpressionStatement(expression)
                : ReturnStatement(expression.WithLeadingTrivia(expression.GetLeadingTrivia().Insert(0, Space)));
        return Block(point, only.WithTrailingTrivia(ElasticLineFeed)).WithTrailingTrivia(ElasticLineFeed);
    }

    private static bool IsIterator(BlockSyntax body) => body
        .DescendantNodes(node => node is not (LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax))
        .Any(node => node is YieldStatementSyntax);
}
