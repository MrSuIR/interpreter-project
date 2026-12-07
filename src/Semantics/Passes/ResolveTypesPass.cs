using Lait.Ast;
using Lait.Ast.Declarations;
using Lait.Ast.Expressions;
using Lait.Ast.Statements;

namespace Lait.Semantics.Passes;

/// <summary>Проверяет совместимость типов выражений, переменных и вызовов.</summary>
public sealed class ResolveTypesPass : AbstractPass
{
    private readonly Dictionary<string, TypeDeclaration> _types = new(StringComparer.Ordinal);
    private readonly Dictionary<Expression, string> _expressionTypes = new();
    private FunctionDeclaration? _function;

    public override void Visit(ProgramNode program)
    {
        foreach (TypeDeclaration type in program.Types)
        {
            _types[type.Name] = type;
        }

        base.Visit(program);
    }

    public override void Visit(LiteralExpression expression)
    {
        _expressionTypes[expression] = expression.Value switch
        {
            int => "int",
            string => "string",
            bool => "bool",
            _ => "unknown",
        };
    }

    public override void Visit(VariableAccessExpression expression)
    {
        _expressionTypes[expression] = expression.Variable.TypeName;
    }

    public override void Visit(BinaryOperationExpression expression)
    {
        base.Visit(expression);
        string left = GetType(expression.Left);
        string right = GetType(expression.Right);
        string result = expression.Operation switch
        {
            BinaryOperation.Add when left == "int" && right == "int" => "int",
            BinaryOperation.Add when left == "string" && right == "string" => "string",
            BinaryOperation.Subtract or BinaryOperation.Multiply or BinaryOperation.Divide
                when left == "int" && right == "int" => "int",
            BinaryOperation.Equal or BinaryOperation.NotEqual when AreCompatible(left, right) => "bool",
            BinaryOperation.LessThan or BinaryOperation.LessThanOrEqual
                or BinaryOperation.GreaterThan or BinaryOperation.GreaterThanOrEqual
                when left == right && (left is "int" or "string") => "bool",
            BinaryOperation.And or BinaryOperation.Or when left == right && (left is "bool" or "int") => "bool",
            _ => throw TypeError($"Операция '{GetSymbol(expression.Operation)}' недопустима для типов {left} и {right}."),
        };
        _expressionTypes[expression] = result;
    }

    public override void Visit(UnaryMinusExpression expression)
    {
        base.Visit(expression);
        if (GetType(expression.Operand) != "int")
        {
            throw TypeError("Унарный минус требует значение типа int.");
        }

        _expressionTypes[expression] = "int";
    }

    public override void Visit(LogicalNotExpression expression)
    {
        base.Visit(expression);
        string type = GetType(expression.Operand);
        if (type is not ("bool" or "int"))
        {
            throw TypeError("Логическое отрицание требует значение типа bool.");
        }

        _expressionTypes[expression] = "bool";
    }

    public override void Visit(ArrayAccessExpression expression)
    {
        base.Visit(expression);
        if (GetType(expression.Index) != "int")
        {
            throw TypeError("Индекс массива должен иметь тип int.");
        }

        string arrayType = GetType(expression.Array);
        if (arrayType == "string")
        {
            _expressionTypes[expression] = "string";
            return;
        }

        if (!IsArrayType(arrayType))
        {
            throw TypeError("Индексировать можно только массив или строку.");
        }

        _expressionTypes[expression] = ElementType(arrayType);
    }

    public override void Visit(ArrayLiteralExpression expression)
    {
        base.Visit(expression);
        string elementType = expression.Elements.Count == 0 ? "unknown" : GetType(expression.Elements[0]);
        foreach (Expression element in expression.Elements.Skip(1))
        {
            if (!AreCompatible(elementType, GetType(element)))
            {
                throw TypeError("Элементы массива должны иметь одинаковый тип.");
            }
        }

        _expressionTypes[expression] = elementType == "unknown" ? "array" : elementType + "[]";
    }

    public override void Visit(ArrayCreationExpression expression)
    {
        base.Visit(expression);
        if (GetType(expression.Size) != "int")
        {
            throw TypeError("Размер массива должен иметь тип int.");
        }

        string arrayType = expression.ArrayTypeName;
        if (!IsArrayType(arrayType))
        {
            // Неименованный массив в записи new int[n].
            arrayType += "[]";
        }

        string expectedElement = ElementType(arrayType);
        if (expression.HasExplicitInitializer && !AreCompatible(expectedElement, GetType(expression.InitialValue)))
        {
            throw TypeError("Начальное значение элемента массива имеет несовместимый тип.");
        }

        _expressionTypes[expression] = expression.ArrayTypeName.EndsWith("[]", StringComparison.Ordinal) ||
            _types.ContainsKey(expression.ArrayTypeName)
            ? expression.ArrayTypeName
            : expression.ArrayTypeName + "[]";
    }

    public override void Visit(FunctionCallExpression expression)
    {
        base.Visit(expression);
        AbstractFunctionDeclaration function = expression.Function;
        for (int index = 0; index < expression.Arguments.Count; index++)
        {
            string? expected = GetBuiltinParameterType(function, index);
            if (function is FunctionDeclaration userFunction)
            {
                expected = userFunction.Parameters[index].TypeName;
            }

            if (expected is not null && expected != "any" && !AreCompatible(expected, GetType(expression.Arguments[index])))
            {
                throw TypeError($"Аргумент {index + 1} функции '{function.Name}' имеет несовместимый тип.");
            }
        }

        _expressionTypes[expression] = function.ResultTypeName;
    }

    public override void Visit(AssignmentExpression expression)
    {
        base.Visit(expression);
        string target = GetType(expression.Left);
        if (!AreCompatible(target, GetType(expression.Right)))
        {
            throw TypeError("Присваиваемое значение имеет несовместимый тип.");
        }

        _expressionTypes[expression] = target;
    }

    public override void Visit(VariableDeclaration declaration)
    {
        base.Visit(declaration);
        if (!AreCompatible(declaration.TypeName, GetType(declaration.InitialValue)))
        {
            throw TypeError($"Инициализатор переменной '{declaration.Name}' имеет несовместимый тип.");
        }
    }

    public override void Visit(FunctionDeclaration declaration)
    {
        _function = declaration;
        base.Visit(declaration);
    }

    public override void Visit(ReturnStatement statement)
    {
        base.Visit(statement);
        if (statement.Value is not null && _function is not null &&
            !AreCompatible(_function.ResultTypeName, GetType(statement.Value)))
        {
            throw TypeError($"Функция '{_function.Name}' возвращает значение несовместимого типа.");
        }
    }

    public override void Visit(IfStatement statement)
    {
        base.Visit(statement);
        CheckCondition(statement.Condition);
    }

    public override void Visit(WhileStatement statement)
    {
        base.Visit(statement);
        CheckCondition(statement.Condition);
    }

    private void CheckCondition(Expression expression)
    {
        string type = GetType(expression);
        if (type is not ("bool" or "int"))
        {
            throw TypeError("Условие должно иметь тип bool или int.");
        }
    }

    private string GetType(Expression expression)
    {
        return _expressionTypes.TryGetValue(expression, out string? type)
            ? type
            : throw new InvalidOperationException("Тип выражения не вычислен.");
    }

    private bool IsArrayType(string type)
    {
        return type == "array" || type.EndsWith("[]", StringComparison.Ordinal) || _types.ContainsKey(type);
    }

    private string ElementType(string arrayType)
    {
        if (arrayType.EndsWith("[]", StringComparison.Ordinal))
        {
            return arrayType[..^2];
        }

        return _types.TryGetValue(arrayType, out TypeDeclaration? declaration)
            ? declaration.ElementTypeName
            : "unknown";
    }

    private bool AreCompatible(string expected, string actual)
    {
        if (expected == "any" || expected == actual || actual == "unknown" || expected == "unknown")
        {
            return true;
        }

        if (expected == "array")
        {
            return IsArrayType(actual);
        }

        if (IsArrayType(expected) && IsArrayType(actual))
        {
            return AreCompatible(ElementType(expected), ElementType(actual));
        }

        return false;
    }

    private static string? GetBuiltinParameterType(AbstractFunctionDeclaration function, int index)
    {
        return function.Name switch
        {
            "abs" or "min" or "max" or "chr" or "intToString" or "intToStr" or "numberToString" => "int",
            "concat" => "string",
            "ord" or "toInt" or "stringToInt" or "parseInt" or "strToInt" => "string",
            "substring" => index == 0 ? "string" : "int",
            "size" or "length" or "stringLength" or "arrayLength" or "copy" or "copyArray" => "any",
            "print" or "readInt" or "readString" or "readLine" or "toString" => "any",
            _ => null,
        };
    }

    private static string GetSymbol(BinaryOperation operation) => operation switch
    {
        BinaryOperation.Add => "+",
        BinaryOperation.Subtract => "-",
        BinaryOperation.Multiply => "*",
        BinaryOperation.Divide => "/",
        BinaryOperation.Equal => "==",
        BinaryOperation.NotEqual => "!=",
        BinaryOperation.LessThan => "<",
        BinaryOperation.LessThanOrEqual => "<=",
        BinaryOperation.GreaterThan => ">",
        BinaryOperation.GreaterThanOrEqual => ">=",
        BinaryOperation.And => "&&",
        BinaryOperation.Or => "||",
        _ => operation.ToString(),
    };

    private static FormatException TypeError(string message) => new(message);
}