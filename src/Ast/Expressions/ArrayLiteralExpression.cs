namespace Lait.Ast.Expressions;

public sealed class ArrayLiteralExpression : Expression
{
    public ArrayLiteralExpression(IReadOnlyList<Expression> elements)
    {
        Elements = elements;
    }

    public IReadOnlyList<Expression> Elements { get; }

    public override void Accept(IAstVisitor visitor)
    {
        visitor.Visit(this);
    }
}