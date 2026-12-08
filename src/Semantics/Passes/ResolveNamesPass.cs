using System.Runtime.CompilerServices;

using Lait.Ast;
using Lait.Ast.Declarations;
using Lait.Ast.Expressions;
using Lait.Ast.Statements;
using Lait.Semantics.Symbols;

using ValueType = Lait.Runtime.ValueType;

namespace Lait.Semantics.Passes;

/// <summary>
/// Проход по AST, устанавливающий соответствие имён и объявлений.
/// </summary>
/// <remarks>
/// Функции и переменные находятся в разных пространствах имён: имя вызова ищется среди функций,
///  остальные имена - среди переменных и параметров.
/// </remarks>
public sealed class ResolveNamesPass : AbstractPass
{
    /// <summary>
    /// Встроенные функции и функции программы по именам.
    /// </summary>
    private readonly Dictionary<string, AbstractFunctionDeclaration> _functions = [];

    /// <summary>
    /// Переменные и параметры, видимые в текущей области видимости.
    /// </summary>
    private SymbolsTable _variables = new(parent: null);

    private readonly Dictionary<string, TypeDeclaration> _declarations = [];
    private readonly Dictionary<string, ValueType> _types = new()
    {
        [ValueType.Int.Name] = ValueType.Int,
        [ValueType.Float.Name] = ValueType.Float,
        [ValueType.Bool.Name] = ValueType.Bool,
        [ValueType.String.Name] = ValueType.String,
    };

    private readonly HashSet<string> _resolving = [];

    public ResolveNamesPass(IReadOnlyDictionary<string, BuiltinFunction> builtins)
    {
        foreach (BuiltinFunction function in builtins.Values)
        {
            _functions.Add(function.Name, function);
        }
    }

    public override void Visit(ProgramNode program)
    {
        foreach (TypeDeclaration declaration in program.Types)
        {
            if (_types.ContainsKey(declaration.Name) || !_declarations.TryAdd(declaration.Name, declaration))
            {
                throw new FormatException($"Тип '{declaration.Name}' уже объявлен.");
            }
        }

        foreach (TypeDeclaration declaration in program.Types)
        {
            ResolveType(new ValueType(declaration.Name));
        }

        // Функции видны во всей программе, поэтому объявляем их до обхода тел.
        foreach (FunctionDeclaration function in program.Functions)
        {
            if (_functions.TryGetValue(function.Name, out AbstractFunctionDeclaration? existing))
            {
                throw new FormatException(existing is BuiltinFunction
                    ? $"Функция '{function.Name}' совпадает со встроенной функцией."
                    : $"Функция '{function.Name}' уже объявлена.");
            }

            _functions.Add(function.Name, function);
        }

        base.Visit(program);
    }

    public override void Visit(FunctionDeclaration declaration)
    {
        // Тело функции видит только свои параметры и переменные; параметры принадлежат области тела.
        if (declaration.ResultType != ValueType.Void)
        {
            declaration.ResultType = ResolveType(declaration.ResultType);
        }

        _variables = new SymbolsTable(parent: null);
        foreach (ParameterDeclaration parameter in declaration.Parameters)
        {
            parameter.Accept(this);
        }

        foreach (Statement statement in declaration.Body.Statements)
        {
            statement.Accept(this);
        }
    }

    public override void Visit(ParameterDeclaration declaration)
    {
        declaration.Type = ResolveType(declaration.Type);
        _variables.DefineSymbol(declaration);
    }

    public override void Visit(BlockStatement statement)
    {
        _variables = new SymbolsTable(_variables);
        try
        {
            base.Visit(statement);
        }
        finally
        {
            _variables = _variables.Parent!;
        }
    }

    public override void Visit(ForLoopStatement statement)
    {
        // Переменная из инициализатора принадлежит области цикла, а тело является вложенной областью.
        _variables = new SymbolsTable(_variables);
        try
        {
            base.Visit(statement);
        }
        finally
        {
            _variables = _variables.Parent!;
        }
    }

    public override void Visit(VariableDeclaration declaration)
    {
        // Инициализатор не видит объявляемую переменную.
        base.Visit(declaration);
        declaration.Type = ResolveType(declaration.Type);
        _variables.DefineSymbol(declaration);
    }

    public override void Visit(ArrayCreationExpression expression)
    {
        base.Visit(expression);
        expression.Type = ResolveType(expression.Type);
        if (expression.Type.ElementType is null)
        {
            throw new FormatException("Ожидался тип массива.");
        }
    }

    public override void Visit(VariableAccessExpression expression)
    {
        expression.Variable = _variables.GetSymbol(expression.Name);
    }

    public override void Visit(FunctionCallExpression expression)
    {
        base.Visit(expression);
        if (!_functions.TryGetValue(expression.Name, out AbstractFunctionDeclaration? function))
        {
            throw new FormatException($"Неизвестная функция '{expression.Name}'.");
        }

        expression.Function = function;
    }

    private ValueType ResolveType(ValueType type)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (type.ElementType is not null)
        {
            return ResolveType(type.ElementType).ArrayOf();
        }

        if (_types.TryGetValue(type.Name, out ValueType? known))
        {
            return known;
        }

        if (!_declarations.TryGetValue(type.Name, out TypeDeclaration? declaration))
        {
            throw new FormatException($"Неизвестный тип '{type.Name}'.");
        }

        if (!_resolving.Add(type.Name))
        {
            throw new FormatException($"Циклическое объявление типа '{type.Name}'.");
        }

        ValueType result = ResolveType(declaration.Definition);
        if (result.ElementType is null)
        {
            throw new FormatException($"Тип '{declaration.Name}' должен обозначать массив.");
        }

        _resolving.Remove(type.Name);
        _types.Add(type.Name, result);
        return result;
    }
}