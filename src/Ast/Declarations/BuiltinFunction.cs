namespace Lait.Ast.Declarations;

/// <summary>
/// Определение встроенной функции языка.
/// </summary>
public sealed class BuiltinFunction : AbstractFunctionDeclaration
{
    private readonly Func<IReadOnlyList<int>, int> _implementation;
    private readonly Func<IReadOnlyList<object?>, object?>? _valueImplementation;

    public BuiltinFunction(
        string name,
        IReadOnlyList<string> parameters,
        bool returnsValue,
        Func<IReadOnlyList<int>, int> implementation)
        : base(name, returnsValue)
    {
        Parameters = parameters;
        _implementation = implementation;
    }

    public BuiltinFunction(
        string name,
        IReadOnlyList<string> parameters,
        string resultTypeName,
        Func<IReadOnlyList<object?>, object?> implementation)
        : base(name, resultTypeName != "void", resultTypeName)
    {
        Parameters = parameters;
        _implementation = arguments =>
        {
            object? result = implementation(arguments.Cast<object?>().ToArray());
            return result is int value ? value : 0;
        };
        _valueImplementation = implementation;
    }

    /// <summary>
    /// Имена параметров функции; все параметры имеют тип int.
    /// </summary>
    public IReadOnlyList<string> Parameters { get; }

    public override int ParameterCount => Parameters.Count;

    /// <summary>
    /// Выполняет функцию. Результат функции с типом void не используется.
    /// </summary>
    public int Invoke(IReadOnlyList<int> arguments)
    {
        return _implementation(arguments);
    }

    public object? InvokeValues(IReadOnlyList<object?> arguments)
    {
        if (_valueImplementation is not null)
        {
            return _valueImplementation(arguments);
        }

        return _implementation(arguments.Select(value => value is int intValue
            ? intValue
            : throw new InvalidOperationException($"Функция '{Name}' ожидает целое число.")).ToArray());
    }

    /// <summary>
    /// Встроенная функция не входит в дерево программы, поэтому посетитель к ней не применяется.
    /// </summary>
    public override void Accept(IAstVisitor visitor)
    {
        throw new InvalidOperationException($"Посетитель не применяется к встроенной функции '{Name}'.");
    }
}