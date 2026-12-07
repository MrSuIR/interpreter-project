using System.Runtime.CompilerServices;

using Lait.Ast;
using Lait.Ast.Declarations;
using Lait.Ast.Expressions;
using Lait.Ast.Statements;
using Lait.Lexemes;

namespace Lait.Parsing;

/// <summary>Разбирает программу Lait и строит AST.</summary>
public class Parser
{
    private readonly Lexer _lexer;
    private Token _current = new(TokenType.EndOfFile);
    private Token _lookahead = new(TokenType.EndOfFile);
    private bool _hasLookahead;
    private int _tokenNumber;
    private bool _started;

    public Parser(Lexer lexer) => _lexer = lexer;

    public ProgramNode ParseProgram()
    {
        if (_started)
        {
            throw new InvalidOperationException("Парсер допускает только один разбор программы.");
        }

        _started = true;
        try
        {
            Advance();
            List<TypeDeclaration> types = [];
            while (_current.Type == TokenType.Type)
            {
                types.Add(ParseTypeDeclaration());
            }

            List<FunctionDeclaration> functions = [ParseFunctionDeclaration()];
            while (_current.Type != TokenType.EndOfFile)
            {
                functions.Add(ParseFunctionDeclaration());
            }

            return new ProgramNode(types, functions);
        }
        catch (InsufficientExecutionStackException)
        {
            throw new InvalidOperationException("Недостаточно стека для разбора вложенного выражения.");
        }
    }

    private TypeDeclaration ParseTypeDeclaration()
    {
        Expect(TokenType.Type);
        string name = ExpectIdentifier();
        Expect(TokenType.Assign);
        string elementType = _current.Type == TokenType.Array
            ? ParseArrayElementType()
            : ParseTypeName();
        if (_current.Type == TokenType.Semicolon)
        {
            Advance();
        }

        return new TypeDeclaration(name, elementType);
    }

    private string ParseArrayElementType()
    {
        Expect(TokenType.Array);
        Expect(TokenType.Of);
        return ParseTypeName();
    }

    private FunctionDeclaration ParseFunctionDeclaration()
    {
        Expect(TokenType.Func);
        string name = ExpectIdentifier();
        Expect(TokenType.OpenParenthesis);
        List<ParameterDeclaration> parameters = _current.Type == TokenType.CloseParenthesis ? [] : ParseParameters();
        Expect(TokenType.CloseParenthesis);
        Expect(TokenType.Colon);
        string resultType = ParseTypeName();
        return new FunctionDeclaration(name, parameters, resultType, ParseBlock());
    }

    private List<ParameterDeclaration> ParseParameters()
    {
        List<ParameterDeclaration> parameters = [ParseParameter()];
        while (_current.Type == TokenType.Comma)
        {
            Advance();
            parameters.Add(ParseParameter());
        }

        return parameters;
    }

    private ParameterDeclaration ParseParameter()
    {
        string name = ExpectIdentifier();
        Expect(TokenType.Colon);
        return new ParameterDeclaration(name, ParseTypeName());
    }

    private string ParseTypeName()
    {
        string name = _current.Type switch
        {
            TokenType.Int => "int",
            TokenType.String => "string",
            TokenType.Bool => "bool",
            TokenType.Void => "void",
            TokenType.Identifier => _current.Value!.ToString(),
            _ => throw SyntaxError("Ожидалось имя типа."),
        };
        Advance();
        while (_current.Type == TokenType.OpenBracket && PeekNext().Type == TokenType.CloseBracket)
        {
            Advance();
            Advance();
            name += "[]";
        }

        return name;
    }

    private BlockStatement ParseBlock()
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        List<Statement> statements = [];
        Expect(TokenType.OpenBrace);
        while (_current.Type != TokenType.CloseBrace)
        {
            if (_current.Type == TokenType.EndOfFile)
            {
                throw SyntaxError("Ожидалась закрывающая фигурная скобка.");
            }

            statements.Add(ParseStatement());
        }

        Expect(TokenType.CloseBrace);
        return new BlockStatement(statements);
    }

    private Statement ParseStatement()
    {
        return _current.Type switch
        {
            TokenType.Int or TokenType.String or TokenType.Bool => ParseVariableDeclaration(),
            TokenType.Identifier when PeekNext().Type == TokenType.Identifier => ParseVariableDeclaration(),
            TokenType.Return => ParseReturnStatement(),
            TokenType.If => ParseIfStatement(),
            TokenType.While => ParseWhileStatement(),
            TokenType.Break => ParseBreakStatement(),
            TokenType.OpenBrace => ParseBlock(),
            _ => ParseExpressionStatement(),
        };
    }

    private VariableDeclarationStatement ParseVariableDeclaration()
    {
        string typeName = ParseTypeName();
        string name = ExpectIdentifier();
        Expect(TokenType.Assign);
        Expression initialValue = ParseExpression();
        Expect(TokenType.Semicolon);
        return new VariableDeclarationStatement(new VariableDeclaration(name, typeName, initialValue));
    }

    private ReturnStatement ParseReturnStatement()
    {
        Expect(TokenType.Return);
        Expression? value = _current.Type == TokenType.Semicolon ? null : ParseExpression();
        Expect(TokenType.Semicolon);
        return new ReturnStatement(value);
    }

    private IfStatement ParseIfStatement()
    {
        Expect(TokenType.If);
        Expression condition = ParseParenthesizedOrExpression();
        Statement thenBranch = ParseStatement();
        Statement? elseBranch = null;
        if (_current.Type == TokenType.Else)
        {
            Advance();
            elseBranch = ParseStatement();
        }

        return new IfStatement(condition, thenBranch, elseBranch);
    }

    private WhileStatement ParseWhileStatement()
    {
        Expect(TokenType.While);
        Expression condition = ParseParenthesizedOrExpression();
        return new WhileStatement(condition, ParseStatement());
    }

    private BreakStatement ParseBreakStatement()
    {
        Expect(TokenType.Break);
        Expect(TokenType.Semicolon);
        return new BreakStatement();
    }

    private Expression ParseParenthesizedOrExpression()
    {
        if (_current.Type == TokenType.OpenParenthesis)
        {
            Advance();
            Expression condition = ParseExpression();
            Expect(TokenType.CloseParenthesis);
            return condition;
        }

        return ParseExpression();
    }

    private ExpressionStatement ParseExpressionStatement()
    {
        Expression expression = ParseExpression();
        Expect(TokenType.Semicolon);
        return new ExpressionStatement(expression);
    }

    private Expression ParseExpression() => ParseAssignmentExpression();

    private Expression ParseAssignmentExpression()
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        Expression left = ParseOrExpression();
        if (_current.Type != TokenType.Assign)
        {
            return left;
        }

        Advance();
        return new AssignmentExpression(left, ParseAssignmentExpression());
    }

    private Expression ParseOrExpression()
    {
        Expression expression = ParseAndExpression();
        while (_current.Type == TokenType.Or)
        {
            Advance();
            expression = new BinaryOperationExpression(expression, BinaryOperation.Or, ParseAndExpression());
        }

        return expression;
    }

    private Expression ParseAndExpression()
    {
        Expression expression = ParseEqualityExpression();
        while (_current.Type == TokenType.And)
        {
            Advance();
            expression = new BinaryOperationExpression(expression, BinaryOperation.And, ParseEqualityExpression());
        }

        return expression;
    }

    private Expression ParseEqualityExpression()
    {
        Expression expression = ParseRelationalExpression();
        while (_current.Type is TokenType.Equal or TokenType.NotEqual)
        {
            BinaryOperation operation = _current.Type == TokenType.Equal ? BinaryOperation.Equal : BinaryOperation.NotEqual;
            Advance();
            expression = new BinaryOperationExpression(expression, operation, ParseRelationalExpression());
        }

        return expression;
    }

    private Expression ParseRelationalExpression()
    {
        Expression expression = ParseAdditiveExpression();
        while (_current.Type is TokenType.LessThan or TokenType.LessThanOrEqual or TokenType.GreaterThan or TokenType.GreaterThanOrEqual)
        {
            BinaryOperation operation = _current.Type switch
            {
                TokenType.LessThan => BinaryOperation.LessThan,
                TokenType.LessThanOrEqual => BinaryOperation.LessThanOrEqual,
                TokenType.GreaterThan => BinaryOperation.GreaterThan,
                _ => BinaryOperation.GreaterThanOrEqual,
            };
            Advance();
            expression = new BinaryOperationExpression(expression, operation, ParseAdditiveExpression());
        }

        return expression;
    }

    private Expression ParseAdditiveExpression()
    {
        Expression expression = ParseMultiplicativeExpression();
        while (_current.Type is TokenType.Plus or TokenType.Minus)
        {
            BinaryOperation operation = _current.Type == TokenType.Plus ? BinaryOperation.Add : BinaryOperation.Subtract;
            Advance();
            expression = new BinaryOperationExpression(expression, operation, ParseMultiplicativeExpression());
        }

        return expression;
    }

    private Expression ParseMultiplicativeExpression()
    {
        Expression expression = ParseUnaryExpression();
        while (_current.Type is TokenType.Multiply or TokenType.Divide)
        {
            BinaryOperation operation = _current.Type == TokenType.Multiply ? BinaryOperation.Multiply : BinaryOperation.Divide;
            Advance();
            expression = new BinaryOperationExpression(expression, operation, ParseUnaryExpression());
        }

        return expression;
    }

    private Expression ParseUnaryExpression()
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (_current.Type == TokenType.Minus)
        {
            Advance();
            return new UnaryMinusExpression(ParseUnaryExpression());
        }

        if (_current.Type == TokenType.Not)
        {
            Advance();
            return new LogicalNotExpression(ParseUnaryExpression());
        }

        return ParsePrimaryExpression();
    }

    private Expression ParsePrimaryExpression()
    {
        if (_current.Type == TokenType.IntLiteral)
        {
            int value = _current.Value!.ToInt();
            Advance();
            return ParsePostfix(new LiteralExpression(value));
        }

        if (_current.Type == TokenType.StringLiteral)
        {
            string value = _current.Value!.ToString();
            Advance();
            return ParsePostfix(new LiteralExpression(value));
        }

        if (_current.Type is TokenType.True or TokenType.False)
        {
            bool value = _current.Type == TokenType.True;
            Advance();
            return ParsePostfix(new LiteralExpression(value));
        }

        if (_current.Type == TokenType.OpenBracket)
        {
            return ParseArrayLiteral();
        }

        if (_current.Type == TokenType.OpenParenthesis)
        {
            Advance();
            Expression expression = ParseExpression();
            Expect(TokenType.CloseParenthesis);
            return ParsePostfix(expression);
        }

        if (_current.Type == TokenType.New)
        {
            Advance();
            string typeName = ParseTypeName();
            TokenType opening = _current.Type;
            if (opening is not (TokenType.OpenBracket or TokenType.OpenParenthesis))
            {
                throw SyntaxError("После типа массива ожидался размер в квадратных или круглых скобках.");
            }

            TokenType closing = opening == TokenType.OpenBracket
                ? TokenType.CloseBracket
                : TokenType.CloseParenthesis;
            Advance();
            Expression size = ParseExpression();
            Expect(closing);
            Expression initialValue = DefaultValueExpression(typeName);
            bool hasExplicitInitializer = false;
            if (_current.Type == TokenType.Of)
            {
                Advance();
                initialValue = ParseExpression();
                hasExplicitInitializer = true;
            }

            return ParsePostfix(new ArrayCreationExpression(typeName, size, initialValue, hasExplicitInitializer));
        }

        if (_current.Type == TokenType.Identifier)
        {
            string name = ExpectIdentifier();
            Expression expression;
            if (_current.Type == TokenType.OpenParenthesis)
            {
                expression = new FunctionCallExpression(name, ParseArgumentList());
            }
            else
            {
                expression = new VariableAccessExpression(name);
                if (_current.Type == TokenType.OpenBracket)
                {
                    Advance();
                    Expression sizeOrIndex = ParseExpression();
                    Expect(TokenType.CloseBracket);
                    if (_current.Type == TokenType.Of)
                    {
                        Advance();
                        expression = new ArrayCreationExpression(name, sizeOrIndex, ParseExpression());
                    }
                    else
                    {
                        expression = new ArrayAccessExpression(expression, sizeOrIndex);
                    }
                }
            }

            return ParsePostfix(expression);
        }

        throw SyntaxError("Ожидалось выражение.");
    }

    private ArrayLiteralExpression ParseArrayLiteral()
    {
        Expect(TokenType.OpenBracket);
        List<Expression> elements = [];
        if (_current.Type != TokenType.CloseBracket)
        {
            elements.Add(ParseExpression());
            while (_current.Type == TokenType.Comma)
            {
                Advance();
                elements.Add(ParseExpression());
            }
        }

        Expect(TokenType.CloseBracket);
        return new ArrayLiteralExpression(elements);
    }

    private Expression ParsePostfix(Expression expression)
    {
        while (_current.Type == TokenType.OpenBracket)
        {
            Advance();
            Expression index = ParseExpression();
            Expect(TokenType.CloseBracket);
            expression = new ArrayAccessExpression(expression, index);
        }

        return expression;
    }

    private Expression DefaultValueExpression(string typeName)
    {
        return typeName is "string" ? new LiteralExpression("")
            : typeName is "bool" ? new LiteralExpression(false)
            : new LiteralExpression(0);
    }

    private List<Expression> ParseArgumentList()
    {
        List<Expression> arguments = [];
        Expect(TokenType.OpenParenthesis);
        if (_current.Type != TokenType.CloseParenthesis)
        {
            arguments.Add(ParseExpression());
            while (_current.Type == TokenType.Comma)
            {
                Advance();
                arguments.Add(ParseExpression());
            }
        }

        Expect(TokenType.CloseParenthesis);
        return arguments;
    }

    private string ExpectIdentifier()
    {
        if (_current.Type != TokenType.Identifier)
        {
            throw SyntaxError("Ожидался идентификатор.");
        }

        string name = _current.Value!.ToString();
        Advance();
        return name;
    }

    private void Expect(TokenType type)
    {
        if (_current.Type != type)
        {
            throw SyntaxError($"Ожидался токен {type}.");
        }

        Advance();
    }

    private Token PeekNext()
    {
        if (!_hasLookahead)
        {
            _lookahead = _lexer.ParseToken();
            _hasLookahead = true;
            if (_lookahead.Type == TokenType.Error)
            {
                throw SyntaxError("Лексическая ошибка.");
            }
        }

        return _lookahead;
    }

    private void Advance()
    {
        _current = _hasLookahead ? TakeLookahead() : _lexer.ParseToken();
        _tokenNumber++;
        if (_current.Type == TokenType.Error)
        {
            throw SyntaxError("Лексическая ошибка.");
        }
    }

    private Token TakeLookahead()
    {
        _hasLookahead = false;
        return _lookahead;
    }

    private FormatException SyntaxError(string message)
    {
        return new FormatException($"Токен {_tokenNumber} ({_current}): {message}");
    }
}