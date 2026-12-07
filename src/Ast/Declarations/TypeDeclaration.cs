namespace Lait.Ast.Declarations;

/// <summary>
/// Объявление пользовательского типа массива.
/// </summary>
public sealed class TypeDeclaration : Declaration
{
    public TypeDeclaration(string name, string elementTypeName)
    {
        Name = name;
        ElementTypeName = elementTypeName;
    }

    public string Name { get; }

    public string ElementTypeName { get; }

    public override void Accept(IAstVisitor visitor)
    {
        visitor.Visit(this);
    }
}