namespace Lait.Ast.Declarations;

/// <summary>
/// Общая информация о переменной или параметре функции.
/// </summary>
public abstract class AbstractVariableDeclaration : Declaration
{
    protected AbstractVariableDeclaration(string name, string typeName = "int")
    {
        Name = name;
        TypeName = typeName;
    }

    public string Name { get; }

    public string TypeName { get; }
}