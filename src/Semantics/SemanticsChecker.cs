using Lait.Ast;
using Lait.Ast.Declarations;
using Lait.Semantics.Passes;

namespace Lait.Semantics;

/// <summary>
/// Проверяет семантику программы до её выполнения.
/// Реализован как фасад над несколькими проходами, каждый из которых реализует шаблон "Посетитель".
/// </summary>
/// <exception cref="FormatException">Бросается при нарушении правил проверки программы.</exception>
public class SemanticsChecker
{
    private readonly IReadOnlyDictionary<string, BuiltinFunction> _builtins;

    public SemanticsChecker(IReadOnlyDictionary<string, BuiltinFunction> builtins)
    {
        _builtins = builtins;
    }

    /// <summary>
    /// Проверяет программу и устанавливает атрибуты её узлов.
    /// </summary>
    public void Check(ProgramNode program)
    {
        try
        {
            program.Accept(new ResolveNamesPass(_builtins));
            program.Accept(new CheckContextSensitiveRulesPass());
            program.Accept(new ResolveTypesPass());
        }
        catch (InsufficientExecutionStackException exception)
        {
            throw new InvalidOperationException("Недостаточно стека для проверки вложенного выражения.", exception);
        }
    }
}