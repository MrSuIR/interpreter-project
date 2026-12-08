namespace Lait.Lexemes;

/// <summary>
/// Виды токенов языка Lait.
/// </summary>
public enum TokenType
{
    /// <summary>Ключевое слово array.</summary>
    Array,

    /// <summary>Ключевое слово of.</summary>
    Of,

    /// <summary>Ключевое слово type.</summary>
    Type,

    /// <summary>Ключевое слово bool.</summary>
    Bool,

    /// <summary>Ключевое слово break.</summary>
    Break,

    /// <summary>Ключевое слово continue.</summary>
    Continue,

    /// <summary>Ключевое слово else.</summary>
    Else,

    /// <summary>Ключевое слово false.</summary>
    False,

    /// <summary>Ключевое слово float.</summary>
    Float,

    /// <summary>Ключевое слово for.</summary>
    For,

    /// <summary>Ключевое слово func.</summary>
    Func,

    /// <summary>Ключевое слово if.</summary>
    If,

    /// <summary>Ключевое слово int.</summary>
    Int,

    /// <summary>Ключевое слово new.</summary>
    New,

    /// <summary>Ключевое слово return.</summary>
    Return,

    /// <summary>Ключевое слово string.</summary>
    String,

    /// <summary>Ключевое слово struct.</summary>
    Struct,

    /// <summary>Ключевое слово true.</summary>
    True,

    /// <summary>Ключевое слово void.</summary>
    Void,

    /// <summary>Ключевое слово while.</summary>
    While,

    /// <summary>Идентификатор.</summary>
    Identifier,

    /// <summary>Целочисленный литерал.</summary>
    IntLiteral,

    /// <summary>Литерал с плавающей точкой.</summary>
    FloatLiteral,

    /// <summary>Строковый литерал.</summary>
    StringLiteral,

    /// <summary>Сложение или конкатенация.</summary>
    Plus,

    /// <summary>Вычитание или унарный минус.</summary>
    Minus,

    /// <summary>Умножение.</summary>
    Multiply,

    /// <summary>Деление.</summary>
    Divide,

    /// <summary>Остаток от деления.</summary>
    Remainder,

    /// <summary>Присваивание.</summary>
    Assign,

    /// <summary>Проверка равенства.</summary>
    Equal,

    /// <summary>Проверка неравенства.</summary>
    NotEqual,

    /// <summary>Сравнение "меньше".</summary>
    LessThan,

    /// <summary>Сравнение "меньше или равно".</summary>
    LessThanOrEqual,

    /// <summary>Сравнение "больше".</summary>
    GreaterThan,

    /// <summary>Сравнение "больше или равно".</summary>
    GreaterThanOrEqual,

    /// <summary>Логическое И.</summary>
    And,

    /// <summary>Логическое ИЛИ.</summary>
    Or,

    /// <summary>Логическое отрицание.</summary>
    Not,

    /// <summary>Точка.</summary>
    Dot,

    /// <summary>Открывающая круглая скобка.</summary>
    OpenParenthesis,

    /// <summary>Закрывающая круглая скобка.</summary>
    CloseParenthesis,

    /// <summary>Открывающая фигурная скобка.</summary>
    OpenBrace,

    /// <summary>Закрывающая фигурная скобка.</summary>
    CloseBrace,

    /// <summary>Открывающая квадратная скобка.</summary>
    OpenBracket,

    /// <summary>Закрывающая квадратная скобка.</summary>
    CloseBracket,

    /// <summary>Запятая.</summary>
    Comma,

    /// <summary>Двоеточие.</summary>
    Colon,

    /// <summary>Точка с запятой.</summary>
    Semicolon,

    /// <summary>Лексическая ошибка.</summary>
    Error,

    /// <summary>Конец файла.</summary>
    EndOfFile,
}