using System.Globalization;
using System.Runtime.CompilerServices;

using Lait.Ast;
using Lait.Ast.Declarations;
using Lait.Ast.Expressions;
using Lait.Ast.Statements;

namespace Lait.Execution;

/// <summary>Выполняет проверенное дерево программы.</summary>
public class AstEvaluator : IAstVisitor
{
    private readonly Stack<object?> _values = [];
    private Dictionary<AbstractVariableDeclaration, object?> _frame = [];
    private Dictionary<string, TypeDeclaration> _types = [];
    private bool _returning;
    private bool _breaking;
    private object? _returnValue;

    public void Execute(ProgramNode program)
    {
        _values.Clear();
        _frame = [];
        _types = program.Types.ToDictionary(type => type.Name, StringComparer.Ordinal);
        _returning = false;
        _breaking = false;
        _returnValue = null;

        try
        {
            program.Accept(this);
        }
        catch (OverflowException)
        {
            throw new InvalidOperationException("Результат операции выходит за диапазон int.");
        }
        catch (DivideByZeroException)
        {
            throw new InvalidOperationException("Деление на ноль.");
        }
        catch (InsufficientExecutionStackException)
        {
            throw new InvalidOperationException("Недостаточно стека для выполнения программы.");
        }
    }

    public void Visit(LiteralExpression expression) => _values.Push(expression.Value);

    public void Visit(BinaryOperationExpression expression)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        expression.Left.Accept(this);
        object? left = _values.Pop();

        if (expression.Operation == BinaryOperation.And && left is bool leftBool && !leftBool)
        {
            _values.Push(false);
            return;
        }

        if (expression.Operation == BinaryOperation.Or && left is bool leftOrBool && leftOrBool)
        {
            _values.Push(true);
            return;
        }

        expression.Right.Accept(this);
        object? right = _values.Pop();
        _values.Push(ApplyBinaryOperation(expression.Operation, left, right));
    }

    public void Visit(UnaryMinusExpression expression)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        expression.Operand.Accept(this);
        object? value = _values.Pop();
        _values.Push(checked(-AsInt(value)));
    }

    public void Visit(LogicalNotExpression expression)
    {
        expression.Operand.Accept(this);
        _values.Push(!AsBool(_values.Pop()));
    }

    public void Visit(FunctionCallExpression expression)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        List<object?> arguments = [];
        foreach (Expression argument in expression.Arguments)
        {
            argument.Accept(this);
            arguments.Add(_values.Pop());
        }

        object? result = expression.Function switch
        {
            BuiltinFunction builtin => builtin.InvokeValues(arguments),
            FunctionDeclaration function => InvokeFunction(function, arguments),
            _ => throw new InvalidOperationException($"Неизвестный вид функции '{expression.Name}'."),
        };

        if (expression.Function.ReturnsValue)
        {
            _values.Push(result);
        }
    }

    public void Visit(VariableAccessExpression expression) => _values.Push(_frame[expression.Variable]);

    public void Visit(ArrayAccessExpression expression)
    {
        object? array = Evaluate(expression.Array);
        int index = AsInt(Evaluate(expression.Index));
        _values.Push(GetArrayElement(array, index));
    }

    public void Visit(ArrayLiteralExpression expression)
    {
        List<object?> elements = [];
        foreach (Expression element in expression.Elements)
        {
            elements.Add(Evaluate(element));
        }

        _values.Push(new ArrayValue(InferElementType(elements), elements));
    }

    public void Visit(ArrayCreationExpression expression)
    {
        int size = AsInt(Evaluate(expression.Size));
        if (size < 0)
        {
            throw new InvalidOperationException("Размер массива не может быть отрицательным.");
        }

        string elementType = ResolveElementType(expression.ArrayTypeName);
        object? initial = expression.HasExplicitInitializer
            ? Evaluate(expression.InitialValue)
            : DefaultArrayElement(elementType);
        List<object?> values = [];
        for (int index = 0; index < size; index++)
        {
            values.Add(initial is ArrayValue array ? CloneArray(array) : initial);
        }

        _values.Push(new ArrayValue(elementType, values));
    }

    public void Visit(AssignmentExpression expression)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        object? value = Evaluate(expression.Right);
        switch (expression.Left)
        {
            case VariableAccessExpression variable:
                _frame[variable.Variable] = value;
                break;
            case ArrayAccessExpression access:
                SetArrayElement(access, value);
                break;
            default:
                throw new InvalidOperationException("Слева от присваивания должна стоять переменная или элемент массива.");
        }

        _values.Push(value);
    }

    public void Visit(ExpressionStatement statement)
    {
        int depth = _values.Count;
        statement.Expression.Accept(this);
        while (_values.Count > depth)
        {
            _values.Pop();
        }
    }

    public void Visit(BlockStatement statement)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        foreach (Statement nested in statement.Statements)
        {
            nested.Accept(this);
            if (_returning || _breaking)
            {
                return;
            }
        }
    }

    public void Visit(VariableDeclarationStatement statement) => statement.Declaration.Accept(this);

    public void Visit(IfStatement statement)
    {
        if (AsBool(Evaluate(statement.Condition)))
        {
            statement.ThenBranch.Accept(this);
        }
        else
        {
            statement.ElseBranch?.Accept(this);
        }
    }

    public void Visit(WhileStatement statement)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        while (AsBool(Evaluate(statement.Condition)))
        {
            statement.Body.Accept(this);
            if (_returning)
            {
                return;
            }

            if (_breaking)
            {
                _breaking = false;
                return;
            }
        }
    }

    public void Visit(BreakStatement statement) => _breaking = true;

    public void Visit(ReturnStatement statement)
    {
        _returnValue = statement.Value is null ? null : Evaluate(statement.Value);
        _returning = true;
    }

    public void Visit(FunctionDeclaration declaration)
    {
    }

    public void Visit(ParameterDeclaration declaration)
    {
    }

    public void Visit(VariableDeclaration declaration) => _frame[declaration] = Evaluate(declaration.InitialValue);

    public void Visit(TypeDeclaration declaration)
    {
    }

    public void Visit(ProgramNode program)
    {
        FunctionDeclaration main = program.Functions.First(function => function.Name == "main");
        InvokeFunction(main, []);
    }

    private object? InvokeFunction(FunctionDeclaration function, IReadOnlyList<object?> arguments)
    {
        Dictionary<AbstractVariableDeclaration, object?> frame = [];
        for (int index = 0; index < function.Parameters.Count; index++)
        {
            frame[function.Parameters[index]] = arguments[index];
        }

        Dictionary<AbstractVariableDeclaration, object?> callerFrame = _frame;
        _frame = frame;
        try
        {
            function.Body.Accept(this);
        }
        finally
        {
            _frame = callerFrame;
        }

        object? result = _returnValue;
        _returning = false;
        _breaking = false;
        _returnValue = null;
        return result;
    }

    private object? Evaluate(Expression expression)
    {
        expression.Accept(this);
        return _values.Pop();
    }

    private void SetArrayElement(ArrayAccessExpression access, object? value)
    {
        object? container = Evaluate(access.Array);
        int index = AsInt(Evaluate(access.Index));
        if (container is ArrayValue array)
        {
            CheckIndex(index, array.Elements.Count);
            array.Elements[index] = value;
            return;
        }

        throw new InvalidOperationException("Индексировать можно только массив или строку.");
    }

    private static object? GetArrayElement(object? container, int index)
    {
        if (container is ArrayValue array)
        {
            CheckIndex(index, array.Elements.Count);
            return array.Elements[index];
        }

        if (container is string text)
        {
            CheckIndex(index, text.Length);
            return text[index].ToString();
        }

        throw new InvalidOperationException("Индексировать можно только массив или строку.");
    }

    private static void CheckIndex(int index, int length)
    {
        if ((uint)index >= (uint)length)
        {
            throw new InvalidOperationException("Индекс массива или строки вне диапазона.");
        }
    }

    private string ResolveElementType(string arrayTypeName)
    {
        if (_types.TryGetValue(arrayTypeName, out TypeDeclaration? declaration))
        {
            return declaration.ElementTypeName;
        }

        return arrayTypeName.EndsWith("[]", StringComparison.Ordinal)
            ? arrayTypeName[..^2]
            : arrayTypeName;
    }

    private static string InferElementType(IReadOnlyList<object?> elements)
    {
        object? first = elements.FirstOrDefault();
        return first switch
        {
            string => "string",
            bool => "bool",
            int => "int",
            ArrayValue array => array.ElementTypeName + "[]",
            _ => "int",
        };
    }

    private object? DefaultArrayElement(string elementType)
    {
        return elementType switch
        {
            "string" => string.Empty,
            "bool" => false,
            "int" => 0,
            _ when _types.ContainsKey(elementType) => new ArrayValue(ResolveElementType(elementType), []),
            _ => 0,
        };
    }

    private static object? ApplyBinaryOperation(BinaryOperation operation, object? left, object? right)
    {
        if (operation is BinaryOperation.Equal or BinaryOperation.NotEqual)
        {
            bool equal = left switch
            {
                ArrayValue leftArray when right is ArrayValue rightArray => ReferenceEquals(leftArray, rightArray),
                _ => Equals(left, right),
            };
            return operation == BinaryOperation.Equal ? equal : !equal;
        }

        if (operation is BinaryOperation.And or BinaryOperation.Or)
        {
            return operation == BinaryOperation.And ? AsBool(left) && AsBool(right) : AsBool(left) || AsBool(right);
        }

        if (left is string leftText && right is string rightText)
        {
            return operation switch
            {
                BinaryOperation.Add => leftText + rightText,
                BinaryOperation.LessThan => string.CompareOrdinal(leftText, rightText) < 0,
                BinaryOperation.LessThanOrEqual => string.CompareOrdinal(leftText, rightText) <= 0,
                BinaryOperation.GreaterThan => string.CompareOrdinal(leftText, rightText) > 0,
                BinaryOperation.GreaterThanOrEqual => string.CompareOrdinal(leftText, rightText) >= 0,
                _ => throw new InvalidOperationException("Недопустимая операция над строками."),
            };
        }

        int leftNumber = AsInt(left);
        int rightNumber = AsInt(right);
        return operation switch
        {
            BinaryOperation.Add => checked(leftNumber + rightNumber),
            BinaryOperation.Subtract => checked(leftNumber - rightNumber),
            BinaryOperation.Multiply => checked(leftNumber * rightNumber),
            BinaryOperation.Divide => checked(leftNumber / rightNumber),
            BinaryOperation.LessThan => leftNumber < rightNumber,
            BinaryOperation.LessThanOrEqual => leftNumber <= rightNumber,
            BinaryOperation.GreaterThan => leftNumber > rightNumber,
            BinaryOperation.GreaterThanOrEqual => leftNumber >= rightNumber,
            _ => throw new InvalidOperationException($"Неизвестная бинарная операция {operation}."),
        };
    }

    private static int AsInt(object? value) => value is int number
        ? number
        : throw new InvalidOperationException("Ожидалось целое число.");

    private static bool AsBool(object? value)
    {
        return value switch
        {
            bool boolean => boolean,
            int number => number != 0,
            _ => throw new InvalidOperationException("Ожидалось булево значение."),
        };
    }

    private static ArrayValue CloneArray(ArrayValue array)
    {
        return new ArrayValue(array.ElementTypeName, array.Elements.Select(element => element is ArrayValue nested ? CloneArray(nested) : element));
    }
}