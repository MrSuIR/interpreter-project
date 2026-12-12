using System.Runtime.CompilerServices;

using Lait.Ast;
using Lait.Ast.Declarations;
using Lait.Ast.Expressions;
using Lait.Ast.Statements;
using Lait.Runtime;

using ValueType = Lait.Runtime.ValueType;

namespace Lait.Execution;

/// <summary>
/// Выполняет ранее разобранную и проверенную программу, используя её AST.
/// </summary>
/// <remarks>
/// Использует атрибуты, установленные при проверке программы: объявления вызываемых функций и переменных.
/// </remarks>
/// <exception cref="InvalidOperationException">Бросается при ошибке в процессе вычислений.</exception>
public class AstEvaluator : IAstVisitor
{
    private const string FloatOutOfRange = "Результат операции выходит за диапазон float.";

    /// <summary>
    /// В стек временно складываются результаты вычисления операндов текущей операции.
    /// </summary>
    private readonly Stack<Value> _values = [];

    /// <summary>
    /// Значения параметров и переменных выполняемого вызова функции.
    /// Объявления уникальны, поэтому перекрытые имена не смешиваются.
    /// </summary>
    private Dictionary<AbstractVariableDeclaration, Value> _frame = [];

    /// <summary>
    /// Переход, начатый инструкцией return, break или continue и ещё не завершённый.
    /// </summary>
    private Jump _jump;

    /// <summary>
    /// Значение, переданное в return.
    /// </summary>
    private Value _returnValue = Value.Void;

    /// <summary>
    /// Переходы, прерывающие последовательное выполнение инструкций.
    /// Блок прекращает выполнение, пока переход не завершён: return завершает вызов функции,
    ///  а break и continue - шаг ближайшего цикла.
    /// </summary>
    private enum Jump
    {
        None,
        Return,
        Break,
        Continue,
    }

    /// <summary>
    /// Выполняет программу, вызывая функцию main.
    /// </summary>
    public void Execute(ProgramNode program)
    {
        _values.Clear();
        _frame = [];
        _jump = Jump.None;
        _returnValue = Value.Void;

        try
        {
            program.Accept(this);
        }
        catch (OverflowException exception)
        {
            throw new InvalidOperationException("Результат операции выходит за диапазон int.", exception);
        }
        catch (DivideByZeroException exception)
        {
            throw new InvalidOperationException("Деление на ноль.", exception);
        }
        catch (InsufficientExecutionStackException exception)
        {
            throw new InvalidOperationException("Недостаточно стека для выполнения программы.", exception);
        }
    }

    public void Visit(LiteralExpression expression)
    {
        _values.Push(expression.Value);
    }

    public void Visit(BinaryOperationExpression expression)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();

        // Логические операции вычисляются по короткой схеме: правый операнд может не понадобиться.
        if (expression.Operation is BinaryOperation.And or BinaryOperation.Or)
        {
            expression.Left.Accept(this);
            bool left = _values.Peek().AsBool();
            if (left == (expression.Operation == BinaryOperation.Or))
            {
                return;
            }

            _values.Pop();
            expression.Right.Accept(this);
            return;
        }

        // Левый операнд вычисляется раньше правого, поэтому правый лежит на вершине стека.
        expression.Left.Accept(this);
        expression.Right.Accept(this);
        Value rightValue = _values.Pop();
        Value leftValue = _values.Pop();

        _values.Push(expression.Operation switch
        {
            BinaryOperation.Equal => new Value(leftValue.Equals(rightValue)),
            BinaryOperation.NotEqual => new Value(!leftValue.Equals(rightValue)),
            _ when leftValue.GetValueType() == ValueType.String =>
                ApplyStringOperation(expression.Operation, leftValue.AsString(), rightValue.AsString()),
            _ when leftValue.GetValueType() == ValueType.Float =>
                ApplyFloatOperation(expression.Operation, leftValue.AsFloat(), rightValue.AsFloat()),
            _ => ApplyIntOperation(expression.Operation, leftValue.AsInt(), rightValue.AsInt()),
        });
    }

    public void Visit(UnaryMinusExpression expression)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();

        expression.Operand.Accept(this);
        Value operand = _values.Pop();
        _values.Push(operand.GetValueType() == ValueType.Float
            ? new Value(-operand.AsFloat())
            : new Value(checked(-operand.AsInt())));
    }

    public void Visit(LogicalNotExpression expression)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();

        expression.Operand.Accept(this);
        _values.Push(new Value(!_values.Pop().AsBool()));
    }

    public void Visit(FunctionCallExpression expression)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();

        // Вычисляем аргументы функции слева направо.
        List<Value> arguments = [];
        foreach (Expression argument in expression.Arguments)
        {
            argument.Accept(this);
            arguments.Add(_values.Pop());
        }

        Value result = expression.Function switch
        {
            BuiltinFunction builtin => builtin.Invoke(arguments),
            FunctionDeclaration function => InvokeFunction(function, arguments),
            _ => throw new InvalidOperationException($"Неизвестный вид функции '{expression.Name}'."),
        };

        // Функция без результата не оставляет значения в стеке.
        if (expression.Function.ReturnsValue)
        {
            _values.Push(result);
        }
    }

    public void Visit(VariableAccessExpression expression)
    {
        _values.Push(_frame[expression.Variable]);
    }

    public void Visit(AssignmentExpression expression)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        expression.Right.Accept(this);
        Value value = _values.Peek();
        if (expression.Left is ArrayAccessExpression access)
        {
            ArrayValue array = Evaluate(access.Array).AsArray();
            int index = GetIndex(access.Index, array.Elements.Length);
            array.Elements[index] = value;
        }
        else if (expression.Left is VariableAccessExpression variable)
        {
            _frame[variable.Variable] = value;
        }
        else
        {
            throw new InvalidOperationException("Слева от присваивания должна стоять переменная или элемент массива.");
        }
    }

    public void Visit(TypeDeclaration declaration)
    {
    }

    public void Visit(ArrayLiteralExpression expression)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        Value[] elements = [.. expression.Elements.Select(Evaluate)];
        _values.Push(new Value(new ArrayValue(expression.ResultType, elements)));
    }

    public void Visit(ArrayCreationExpression expression)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        int count = Evaluate(expression.Size).AsInt();
        if (count < 0)
        {
            throw new InvalidOperationException("Размер массива не может быть отрицательным.");
        }

        Value initial = expression.InitialValue is null
            ? ArrayValue.DefaultElement(expression.Type.ElementType!)
            : Evaluate(expression.InitialValue);
        Value[] elements = new Value[count];
        for (int i = 0; i < count; i++)
        {
            elements[i] = ArrayValue.Copy(initial);
        }

        _values.Push(new Value(new ArrayValue(expression.Type, elements)));
    }

    public void Visit(ArrayAccessExpression expression)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        Value container = Evaluate(expression.Array);
        if (container.GetValueType() == ValueType.String)
        {
            string text = container.AsString();
            _values.Push(new Value(text[GetIndex(expression.Index, text.Length)].ToString()));
        }
        else
        {
            Value[] elements = container.AsArray().Elements;
            _values.Push(elements[GetIndex(expression.Index, elements.Length)]);
        }
    }

    public void Visit(ExpressionStatement statement)
    {
        int depth = _values.Count;
        statement.Expression.Accept(this);

        // Результат выражения отбрасывается.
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
            if (_jump != Jump.None)
            {
                return;
            }
        }
    }

    public void Visit(VariableDeclarationStatement statement)
    {
        statement.Declaration.Accept(this);
    }

    public void Visit(IfElseStatement statement)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (EvaluateCondition(statement.Condition))
        {
            statement.ThenBranch.Accept(this);
        }
        else
        {
            statement.ElseBranch?.Accept(this);
        }
    }

    public void Visit(WhileLoopStatement statement)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        while (EvaluateCondition(statement.Condition))
        {
            statement.Body.Accept(this);
            if (CompleteLoopIteration())
            {
                return;
            }
        }
    }

    public void Visit(ForLoopStatement statement)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        statement.Initializer.Accept(this);
        while (EvaluateCondition(statement.Condition))
        {
            statement.Body.Accept(this);
            if (CompleteLoopIteration())
            {
                return;
            }

            // После continue цикл for тоже выполняет шаг.
            statement.Step.Accept(this);
        }
    }

    public void Visit(BreakLoopStatement statement)
    {
        _jump = Jump.Break;
    }

    public void Visit(ContinueLoopStatement statement)
    {
        _jump = Jump.Continue;
    }

    public void Visit(ReturnStatement statement)
    {
        if (statement.Value is not null)
        {
            statement.Value.Accept(this);
            _returnValue = _values.Pop();
        }

        _jump = Jump.Return;
    }

    public void Visit(FunctionDeclaration declaration)
    {
        // Объявление функции ничего не выполняет: тело выполняется при вызове.
    }

    public void Visit(ParameterDeclaration declaration)
    {
        // Параметры получают значения при вызове функции.
    }

    public void Visit(VariableDeclaration declaration)
    {
        declaration.InitialValue.Accept(this);
        _frame[declaration] = _values.Pop();
    }

    public void Visit(ProgramNode program)
    {
        FunctionDeclaration main = program.Functions.First(function => function.Name == ProgramNode.EntryPointName);
        InvokeFunction(main, []);
    }

    /// <summary>
    /// Выполняет арифметическую операцию или сравнение двух чисел типа int.
    /// </summary>
    private static Value ApplyIntOperation(BinaryOperation operation, int left, int right)
    {
        return operation switch
        {
            BinaryOperation.Add => new Value(checked(left + right)),
            BinaryOperation.Subtract => new Value(checked(left - right)),
            BinaryOperation.Multiply => new Value(checked(left * right)),
            BinaryOperation.Divide => new Value(checked(left / right)),

            // Расширяем делимое, чтобы int.MinValue % -1 давало ноль без переполнения.
            BinaryOperation.Remainder => new Value((int)((long)left % right)),
            BinaryOperation.LessThan => new Value(left < right),
            BinaryOperation.LessThanOrEqual => new Value(left <= right),
            BinaryOperation.GreaterThan => new Value(left > right),
            BinaryOperation.GreaterThanOrEqual => new Value(left >= right),
            _ => throw new InvalidOperationException($"Неизвестная операция {operation} для int."),
        };
    }

    /// <summary>
    /// Выполняет арифметическую операцию или сравнение двух чисел типа float.
    /// </summary>
    private static Value ApplyFloatOperation(BinaryOperation operation, double left, double right)
    {
        if (operation == BinaryOperation.Divide && right == 0.0)
        {
            throw new DivideByZeroException();
        }

        return operation switch
        {
            BinaryOperation.Add => FiniteFloat(left + right),
            BinaryOperation.Subtract => FiniteFloat(left - right),
            BinaryOperation.Multiply => FiniteFloat(left * right),
            BinaryOperation.Divide => FiniteFloat(left / right),
            BinaryOperation.LessThan => new Value(left < right),
            BinaryOperation.LessThanOrEqual => new Value(left <= right),
            BinaryOperation.GreaterThan => new Value(left > right),
            BinaryOperation.GreaterThanOrEqual => new Value(left >= right),
            _ => throw new InvalidOperationException($"Неизвестная операция {operation} для float."),
        };
    }

    /// <summary>
    /// Проверяет, что результат операции над float является конечным числом.
    /// </summary>
    private static Value FiniteFloat(double result)
    {
        return double.IsFinite(result) ? new Value(result) : throw new InvalidOperationException(FloatOutOfRange);
    }

    private bool EvaluateCondition(Expression condition)
    {
        condition.Accept(this);
        return _values.Pop().AsBool();
    }

    /// <summary>
    /// Завершает шаг цикла после выполнения тела и возвращает истину, если цикл нужно прекратить.
    /// </summary>
    private bool CompleteLoopIteration()
    {
        switch (_jump)
        {
            case Jump.Break:
                _jump = Jump.None;
                return true;
            case Jump.Continue:
                _jump = Jump.None;
                return false;
            default:
                // return прекращает цикл и продолжает выход из функции.
                return _jump == Jump.Return;
        }
    }

    /// <summary>
    /// Выполняет функцию программы в новом кадре вызова и возвращает её результат.
    /// </summary>
    private Value InvokeFunction(FunctionDeclaration function, IReadOnlyList<Value> arguments)
    {
        // Параметры передаются по значению.
        Dictionary<AbstractVariableDeclaration, Value> frame = [];
        for (int index = 0; index < function.Parameters.Count; index++)
        {
            frame[function.Parameters[index]] = arguments[index];
        }

        Dictionary<AbstractVariableDeclaration, Value> callerFrame = _frame;
        _frame = frame;
        try
        {
            function.Body.Accept(this);
        }
        finally
        {
            _frame = callerFrame;
        }

        Value result = _returnValue;
        _jump = Jump.None;
        _returnValue = Value.Void;
        return result;
    }

    private int GetIndex(Expression expression, int length)
    {
        int index = Evaluate(expression).AsInt();
        if ((uint)index >= (uint)length)
        {
            throw new InvalidOperationException("Индекс массива или строки вне диапазона.");
        }

        return index;
    }

    private Value Evaluate(Expression expression)
    {
        expression.Accept(this);
        return _values.Pop();
    }

    private static Value ApplyStringOperation(BinaryOperation operation, string left, string right)
    {
        if (operation == BinaryOperation.Add)
        {
            return new Value(left + right);
        }

        int order = string.CompareOrdinal(left, right);
        return operation switch
        {
            BinaryOperation.LessThan => new Value(order < 0),
            BinaryOperation.LessThanOrEqual => new Value(order <= 0),
            BinaryOperation.GreaterThan => new Value(order > 0),
            BinaryOperation.GreaterThanOrEqual => new Value(order >= 0),
            _ => throw new InvalidOperationException("Недопустимая операция над строками."),
        };
    }
}