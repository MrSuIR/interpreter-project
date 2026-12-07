namespace Lait.Ast.Expressions;

/// <summary>
/// Целочисленный литерал.
/// </summary>
public sealed class LiteralExpression : Expression
{
    public LiteralExpression(int value)
        : this((object)value)
    {
    }

    public LiteralExpression(string value)
        : this((object)value)
    {
    }

    public LiteralExpression(bool value)
        : this((object)value)
    {
    }

    public LiteralExpression(object value)
    {
        Value = value;
    }

    public object Value { get; }

    public override void Accept(IAstVisitor visitor)
    {
        visitor.Visit(this);
    }
}