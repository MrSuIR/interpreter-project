using System.Globalization;

using Lait.Ast.Declarations;

namespace Lait.Execution;

/// <summary>Встроенные функции языка и функции расширений строк и массивов.</summary>
public class Builtins
{
    public Builtins(IEnvironment environment)
    {
        List<BuiltinFunction> core =
        [
            new(
                "print",
                ["value"],
                "void",
                arguments =>
                {
                    environment.WriteLine(FormatValue(arguments[0]));
                    return null;
                }),
            new("readInt", [], true, _ => ReadInteger(environment)),
            new("abs", ["value"], true, arguments => Math.Abs(arguments[0])),
            new("min", ["left", "right"], true, arguments => Math.Min(arguments[0], arguments[1])),
            new("max", ["left", "right"], true, arguments => Math.Max(arguments[0], arguments[1])),
        ];

        Functions = core.ToDictionary(function => function.Name);

        List<BuiltinFunction> extensions =
        [
            new("readString", [], "string", _ => environment.ReadLine() ?? throw new InvalidOperationException("readString(): достигнут конец ввода.")),
            new("readLine", [], "string", _ => environment.ReadLine() ?? throw new InvalidOperationException("readLine(): достигнут конец ввода.")),
            new("concat", ["left", "right"], "string", arguments => AsString(arguments[0]) + AsString(arguments[1])),
            new("size", ["value"], "int", arguments => arguments[0] switch
            {
                string text => text.Length,
                ArrayValue array => array.Elements.Count,
                _ => throw new InvalidOperationException("size(): ожидалась строка или массив."),
            }),
            new("length", ["value"], "int", arguments => arguments[0] switch
            {
                string text => text.Length,
                ArrayValue array => array.Elements.Count,
                _ => throw new InvalidOperationException("length(): ожидалась строка или массив."),
            }),
            new("stringLength", ["value"], "int", arguments => AsString(arguments[0]).Length),
            new("arrayLength", ["value"], "int", arguments => arguments[0] is ArrayValue array
                ? array.Elements.Count
                : throw new InvalidOperationException("arrayLength(): ожидался массив.")),
            new("substring", ["value", "start", "length"], "string", arguments =>
            {
                string text = AsString(arguments[0]);
                int start = AsInt(arguments[1]);
                int length = AsInt(arguments[2]);
                if (start < 0 || length < 0 || start > text.Length - length)
                {
                    throw new InvalidOperationException("substring(): индекс вне диапазона.");
                }

                return text.Substring(start, length);
            }),
            new("chr", ["value"], "string", arguments =>
            {
                int code = AsInt(arguments[0]);
                if (code < 0 || code > 0x10FFFF || code is >= 0xD800 and <= 0xDFFF)
                {
                    throw new InvalidOperationException($"Недопустимый код символа {code}.");
                }

                return char.ConvertFromUtf32(code);
            }),
            new("ord", ["value"], "int", arguments =>
            {
                string text = AsString(arguments[0]);
                if (text.Length == 0)
                {
                    return -1;
                }

                return text.Length > 1 && char.IsHighSurrogate(text[0]) && char.IsLowSurrogate(text[1])
                    ? char.ConvertToUtf32(text, 0)
                    : text[0];
            }),
            new("toInt", ["value"], "int", arguments => ParseInteger(AsString(arguments[0]))),
            new("stringToInt", ["value"], "int", arguments => ParseInteger(AsString(arguments[0]))),
            new("parseInt", ["value"], "int", arguments => ParseInteger(AsString(arguments[0]))),
            new("strToInt", ["value"], "int", arguments => ParseInteger(AsString(arguments[0]))),
            new("toString", ["value"], "string", arguments => FormatValue(arguments[0])),
            new("intToString", ["value"], "string", arguments => AsInt(arguments[0]).ToString(CultureInfo.InvariantCulture)),
            new("intToStr", ["value"], "string", arguments => AsInt(arguments[0]).ToString(CultureInfo.InvariantCulture)),
            new("numberToString", ["value"], "string", arguments => AsInt(arguments[0]).ToString(CultureInfo.InvariantCulture)),
            new("copy", ["value"], "array", arguments => CloneArray(arguments[0])),
            new("copyArray", ["value"], "array", arguments => CloneArray(arguments[0])),
        ];

        AllFunctions = core.Concat(extensions).ToDictionary(function => function.Name);
    }

    /// <summary>Совместимый с предыдущей версией набор числовых функций.</summary>
    public IReadOnlyDictionary<string, BuiltinFunction> Functions { get; }

    /// <summary>Полный набор, используемый интерпретатором.</summary>
    public IReadOnlyDictionary<string, BuiltinFunction> AllFunctions { get; }

    private static string FormatValue(object? value)
    {
        return value switch
        {
            null => string.Empty,
            string text => text,
            int number => number.ToString(CultureInfo.InvariantCulture),
            bool boolean => boolean ? "true" : "false",
            ArrayValue array => "[" + string.Join(", ", array.Elements.Select(FormatValue)) + "]",
            _ => value.ToString() ?? string.Empty,
        };
    }

    private static string AsString(object? value) => value as string
        ?? throw new InvalidOperationException("Ожидалась строка.");

    private static int AsInt(object? value) => value is int number
        ? number
        : throw new InvalidOperationException("Ожидалось целое число.");

    private static int ReadInteger(IEnvironment environment)
    {
        string? line = environment.ReadLine();
        if (line is null)
        {
            throw new InvalidOperationException("readInt(): достигнут конец ввода.");
        }

        string text = line.Trim(' ', '\t');
        int start = text.Length > 0 && text[0] is '+' or '-' ? 1 : 0;
        if (start == text.Length)
        {
            throw new InvalidOperationException("readInt(): ожидалось целое число.");
        }

        for (int index = start; index < text.Length; index++)
        {
            if (!char.IsAsciiDigit(text[index]))
            {
                throw new InvalidOperationException("readInt(): неверный формат целого числа.");
            }
        }

        if (!int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value))
        {
            throw new InvalidOperationException("readInt(): число вне диапазона int.");
        }

        return value;
    }

    private static int ParseInteger(string text)
    {
        string trimmed = text.TrimStart(' ', '\t');
        int sign = trimmed.StartsWith('-') ? -1 : 1;
        int index = trimmed.Length > 0 && trimmed[0] is '+' or '-' ? 1 : 0;
        long value = 0;
        while (index < trimmed.Length && char.IsAsciiDigit(trimmed[index]))
        {
            value = Math.Min(2147483648L, value * 10 + trimmed[index++] - '0');
        }

        return sign < 0
            ? value >= 2147483648L ? int.MinValue : (int)-value
            : value >= 2147483647L ? int.MaxValue : (int)value;
    }

    private static ArrayValue CloneArray(object? value)
    {
        if (value is not ArrayValue array)
        {
            throw new InvalidOperationException("copy(): ожидался массив.");
        }

        return new ArrayValue(array.ElementTypeName, array.Elements.Select(element => element is ArrayValue nested ? CloneArray(nested) : element));
    }
}