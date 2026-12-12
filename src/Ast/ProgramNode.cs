using Lait.Ast.Declarations;

namespace Lait.Ast;

/// <summary>
/// Корень AST с объявлениями типов и функций программы.
/// </summary>
public sealed class ProgramNode : AstNode
{
    public const string EntryPointName = "main";

    public ProgramNode(IReadOnlyList<FunctionDeclaration> functions)
        : this([], functions)
    {
    }

    public ProgramNode(
        IReadOnlyList<TypeDeclaration> types,
        IReadOnlyList<FunctionDeclaration> functions)
    {
        Types = types;
        Functions = functions;
    }

    public IReadOnlyList<TypeDeclaration> Types { get; }

    public IReadOnlyList<FunctionDeclaration> Functions { get; }

    public override void Accept(IAstVisitor visitor)
    {
        visitor.Visit(this);
    }
}