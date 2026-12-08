using System.Runtime.CompilerServices;

namespace Lait.Runtime;

/// <summary>Изменяемое хранилище элементов массива.</summary>
public sealed class ArrayValue(ValueType type, Value[] elements)
{
    public ValueType Type { get; } = type;

    public Value[] Elements { get; } = elements;

    public static Value Copy(Value value)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (value.GetValueType().ElementType is null)
        {
            return value;
        }

        ArrayValue array = value.AsArray();
        return new Value(new ArrayValue(array.Type, Array.ConvertAll(array.Elements, Copy)));
    }

    public static Value DefaultElement(ValueType type)
    {
        if (type.ElementType is not null)
        {
            return new Value(new ArrayValue(type, []));
        }

        if (type == ValueType.String)
        {
            return new Value(string.Empty);
        }

        if (type == ValueType.Bool)
        {
            return new Value(false);
        }

        return type == ValueType.Float ? new Value(0.0) : new Value(0);
    }
}