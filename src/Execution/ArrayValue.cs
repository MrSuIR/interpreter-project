namespace Lait.Execution;

/// <summary>Изменяемый массив языка. Передача и присваивание сохраняют ссылку.</summary>
public sealed class ArrayValue
{
    public ArrayValue(string elementTypeName, IEnumerable<object?> values)
    {
        ElementTypeName = elementTypeName;
        Elements = values.ToList();
    }

    public string ElementTypeName { get; }

    public List<object?> Elements { get; }
}