using ValueType = Lait.Runtime.ValueType;

namespace Lait.Ast.Declarations;

/// <summary>
/// Объявление пользовательского типа массива.
/// </summary>
public sealed class TypeDeclaration : Declaration
{
    public TypeDeclaration(string name, ValueType definition)
    {
        Name = name;
        Definition = definition;
    }

    public string Name { get; }

    public ValueType Definition { get; }

    public override void Accept(IAstVisitor visitor)
    {
        visitor.Visit(this);
    }
}