using ValueType = Lait.Runtime.ValueType;

namespace Lait.Ast.Expressions;

public sealed class ArrayCreationExpression : Expression
{
    public ArrayCreationExpression(
        ValueType type,
        Expression size,
        Expression? initialValue)
    {
        Type = type;
        Size = size;
        InitialValue = initialValue;
    }

    public ValueType Type { get; set; }

    public Expression Size { get; }

    public Expression? InitialValue { get; }

    public override void Accept(IAstVisitor visitor)
    {
        visitor.Visit(this);
    }
}