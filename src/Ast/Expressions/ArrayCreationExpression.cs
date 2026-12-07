namespace Lait.Ast.Expressions;

public sealed class ArrayCreationExpression : Expression
{
    public ArrayCreationExpression(
        string arrayTypeName,
        Expression size,
        Expression initialValue,
        bool hasExplicitInitializer = true)
    {
        ArrayTypeName = arrayTypeName;
        Size = size;
        InitialValue = initialValue;
        HasExplicitInitializer = hasExplicitInitializer;
    }

    public string ArrayTypeName { get; }

    public Expression Size { get; }

    public Expression InitialValue { get; }

    public bool HasExplicitInitializer { get; }

    public override void Accept(IAstVisitor visitor)
    {
        visitor.Visit(this);
    }
}