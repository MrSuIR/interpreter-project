namespace Lait.Ast.Declarations;

/// <summary>
/// Объявление параметра функции типа int.
/// </summary>
public sealed class ParameterDeclaration : AbstractVariableDeclaration
{
    public ParameterDeclaration(string name)
        : this(name, "int")
    {
    }

    public ParameterDeclaration(string name, string typeName)
        : base(name, typeName)
    {
    }

    public override void Accept(IAstVisitor visitor)
    {
        visitor.Visit(this);
    }
}