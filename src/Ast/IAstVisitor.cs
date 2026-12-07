using Lait.Ast.Declarations;
using Lait.Ast.Expressions;
using Lait.Ast.Statements;

namespace Lait.Ast;

/// <summary>
/// Посетитель узлов синтаксического дерева.
/// </summary>
public interface IAstVisitor
{
    void Visit(LiteralExpression expression);

    void Visit(BinaryOperationExpression expression);

    void Visit(UnaryMinusExpression expression);

    void Visit(FunctionCallExpression expression);

    void Visit(VariableAccessExpression expression);

    void Visit(AssignmentExpression expression);

    void Visit(ArrayAccessExpression expression);

    void Visit(ArrayLiteralExpression expression);

    void Visit(ArrayCreationExpression expression);

    void Visit(LogicalNotExpression expression);

    void Visit(ExpressionStatement statement);

    void Visit(BlockStatement statement);

    void Visit(VariableDeclarationStatement statement);

    void Visit(ReturnStatement statement);

    void Visit(IfStatement statement);

    void Visit(WhileStatement statement);

    void Visit(BreakStatement statement);

    void Visit(FunctionDeclaration declaration);

    void Visit(ParameterDeclaration declaration);

    void Visit(VariableDeclaration declaration);

    void Visit(ProgramNode program);

    void Visit(TypeDeclaration declaration);
}