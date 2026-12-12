using System.Globalization;

using Lait.Ast.Declarations;
using Lait.Runtime;

using ValueType = Lait.Runtime.ValueType;

namespace Lait.Execution;

/// <summary>
/// Объект, предоставляющий доступ к встроенным функциям языка.
/// </summary>
public class Builtins
{
    public Builtins(IEnvironment environment)
    {
        List<BuiltinFunction> functions =
        [
            new(
                "print", // print(value): void - выводит int, bool, строку или массив и завершает строку
                [new("value", ValueType.Int)],
                ValueType.Void,
                arguments =>
                {
                    environment.WriteLine(arguments[0].ToString());
                    return Value.Void;
                },
                type => type == ValueType.Float ? null : ValueType.Void),

            new(
                "printFloat", // printFloat(value: float): void - выводит число с шестью цифрами после точки
                [new("value", ValueType.Float)],
                ValueType.Void,
                arguments =>
                {
                    environment.WriteLine(arguments[0].AsFloat().ToString("F6", CultureInfo.InvariantCulture));
                    return Value.Void;
                }),

            new(
                "readInt", // readInt(): int - читает одну строку ввода и возвращает целое число
                [],
                ValueType.Int,
                _ => new Value(ReadInteger(environment))),

            new(
                "readFloat", // readFloat(): float - читает одну строку ввода и возвращает число с плавающей точкой
                [],
                ValueType.Float,
                _ => new Value(ParseFloat(ReadNumberLine(environment, "readFloat"), "readFloat", allowExponent: false))),

            new(
                "abs", // abs(value: int): int - возвращает модуль числа
                [new("value", ValueType.Int)],
                ValueType.Int,
                arguments => new Value(Math.Abs(arguments[0].AsInt()))),

            new(
                "min", // min(left: int, right: int): int - возвращает меньшее из двух чисел
                [new("left", ValueType.Int), new("right", ValueType.Int)],
                ValueType.Int,
                arguments => new Value(Math.Min(arguments[0].AsInt(), arguments[1].AsInt()))),

            new(
                "max", // max(left: int, right: int): int - возвращает большее из двух чисел
                [new("left", ValueType.Int), new("right", ValueType.Int)],
                ValueType.Int,
                arguments => new Value(Math.Max(arguments[0].AsInt(), arguments[1].AsInt()))),

            new(
                "toFloat", // toFloat(value): float - преобразует целое число или строку в float
                [new("value", ValueType.Int)],
                ValueType.Float,
                arguments => arguments[0].GetValueType() == ValueType.String
                    ? new Value(ParseFloat(arguments[0].AsString().Trim(' ', '\t'), "toFloat", allowExponent: true))
                    : new Value((double)arguments[0].AsInt()),
                type => type == ValueType.Int || type == ValueType.String ? ValueType.Float : null),

            new(
                "toInt", // toInt(value): int - отбрасывает дробную часть float или читает целое число в начале строки
                [new("value", ValueType.Float)],
                ValueType.Int,
                arguments => arguments[0].GetValueType() == ValueType.String
                    ? new Value(ParseInteger(arguments[0].AsString()))
                    : new Value(TruncateToInteger(arguments[0].AsFloat())),
                type => type == ValueType.Float || type == ValueType.String ? ValueType.Int : null),

            new(
                "readString",
                [],
                ValueType.String,
                _ => new Value(environment.ReadLine()
                ?? throw new InvalidOperationException("readString(): достигнут конец ввода."))),

            new(
                "concat",
                [new("left", ValueType.String), new("right", ValueType.String)],
                ValueType.String,
                args => new Value(args[0].AsString() + args[1].AsString())),

            new(
                "substring",
                [new("text", ValueType.String), new("start", ValueType.Int), new("length", ValueType.Int)],
                ValueType.String,
                args => Substring(args[0].AsString(), args[1].AsInt(), args[2].AsInt())),

            new(
                "size",
                [new("value", ValueType.String)],
                ValueType.Int,
                args => new Value(args[0].GetValueType() == ValueType.String
                    ? args[0].AsString().Length : args[0].AsArray().Elements.Length),
                type => type == ValueType.String || type.ElementType is not null ? ValueType.Int : null),

            new(
                "copy",
                [new("value", ValueType.Unspecified.ArrayOf())],
                ValueType.Unspecified.ArrayOf(),
                args => ArrayValue.Copy(args[0]),
                type => type.ElementType is null ? null : type),

            new(
                "stringLength",
                [new("value", ValueType.String)],
                ValueType.Int,
                args => new Value(args[0].AsString().Length)),

            new(
                "arrayLength",
                [new("value", ValueType.Unspecified.ArrayOf())],
                ValueType.Int,
                args => new Value(args[0].AsArray().Elements.Length)),

            new(
                "toString",
                [new("value", ValueType.Int)],
                ValueType.String,
                args => new Value(args[0].ToString()),
                _ => ValueType.String),

            new(
                "intToString",
                [new("value", ValueType.Int)],
                ValueType.String,
                args => new Value(args[0].ToString())),

            new(
                "stringToInt",
                [new("value", ValueType.String)],
                ValueType.Int,
                args => new Value(ParseInteger(args[0].AsString()))),

            new(
                "chr",
                [new("value", ValueType.Int)],
                ValueType.String,
                args => Character(args[0].AsInt())),

            new(
                "ord",
                [new("value", ValueType.String)],
                ValueType.Int,
                args => CharacterCode(args[0].AsString())),
        ];

        Dictionary<string, BuiltinFunction> table = functions.ToDictionary(function => function.Name);
        AddAliases(table, "size", "length");
        AddAliases(table, "copy", "copyArray");
        AddAliases(table, "readString", "readLine");
        AddAliases(table, "intToString", "intToStr", "numberToString");
        AddAliases(table, "stringToInt", "parseInt", "strToInt");
        Functions = table;
    }

    /// <summary>
    /// Встроенные функции языка по именам.
    /// </summary>
    public IReadOnlyDictionary<string, BuiltinFunction> Functions { get; }

    private static void AddAliases(Dictionary<string, BuiltinFunction> table, string name, params string[] aliases)
    {
        BuiltinFunction original = table[name];
        foreach (string alias in aliases)
        {
            table.Add(alias, new BuiltinFunction(
                alias,
                original.Parameters,
                original.ResultType,
                original.Invoke,
                original.UnarySignature));
        }
    }

    private static Value Substring(string text, int start, int length)
    {
        if (start < 0 || length < 0 || start > text.Length - length)
        {
            throw new InvalidOperationException("substring(): индекс вне диапазона.");
        }

        return new Value(text.Substring(start, length));
    }

    private static Value Character(int code)
    {
        if (!System.Text.Rune.IsValid(code))
        {
            throw new InvalidOperationException("Недопустимый код символа.");
        }

        return new Value(char.ConvertFromUtf32(code));
    }

    private static Value CharacterCode(string text)
    {
        if (text.Length == 0)
        {
            return new Value(-1);
        }

        return new Value(char.IsSurrogatePair(text, 0) ? char.ConvertToUtf32(text, 0) : text[0]);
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

    private static int ReadInteger(IEnvironment environment)
    {
        string text = ReadNumberLine(environment, "readInt");
        int start = text.Length > 0 && text[0] is '+' or '-' ? 1 : 0;
        if (start == text.Length)
        {
            throw new InvalidOperationException("readInt(): ожидалось целое число.");
        }

        if (SkipDigits(text, start) != text.Length)
        {
            throw new InvalidOperationException("readInt(): неверный формат целого числа.");
        }

        if (!int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value))
        {
            throw new InvalidOperationException("readInt(): число вне диапазона int.");
        }

        return value;
    }

    private static double ParseFloat(string text, string functionName, bool allowExponent)
    {
        int start = text.Length > 0 && text[0] is '+' or '-' ? 1 : 0;
        if (start == text.Length)
        {
            throw new InvalidOperationException($"{functionName}(): ожидалось число.");
        }

        int end = SkipDigits(text, start);
        bool valid = end > start;
        if (end < text.Length && text[end] == '.')
        {
            int fractionStart = end + 1;
            end = SkipDigits(text, fractionStart);
            valid = valid && end > fractionStart;
        }

        // toString может вернуть экспоненциальную запись, которую должен прочитать toFloat.
        if (allowExponent && end < text.Length && text[end] is 'e' or 'E')
        {
            end++;
            if (end < text.Length && text[end] is '+' or '-')
            {
                end++;
            }

            int exponentStart = end;
            end = SkipDigits(text, exponentStart);
            valid = valid && end > exponentStart;
        }

        if (!valid || end != text.Length)
        {
            throw new InvalidOperationException($"{functionName}(): неверный формат числа.");
        }

        double value = double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
        if (!double.IsFinite(value))
        {
            throw new InvalidOperationException($"{functionName}(): число вне диапазона float.");
        }

        return value;
    }

    /// <summary>
    /// Читает строку ввода и убирает начальные и конечные пробелы и табуляции.
    /// </summary>
    private static string ReadNumberLine(IEnvironment environment, string functionName)
    {
        string line = environment.ReadLine()
            ?? throw new InvalidOperationException($"{functionName}(): достигнут конец ввода.");
        return line.Trim(' ', '\t');
    }

    /// <summary>
    /// Возвращает позицию первого символа, не являющегося десятичной цифрой, начиная с указанной.
    /// </summary>
    private static int SkipDigits(string text, int start)
    {
        int index = start;
        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            index++;
        }

        return index;
    }

    private static int TruncateToInteger(double value)
    {
        // Отбрасывание дробной части даёт int, только если число строго между этими границами.
        if (value <= -2147483649.0 || value >= 2147483648.0)
        {
            throw new InvalidOperationException("toInt(): число вне диапазона int.");
        }

        return (int)value;
    }
}