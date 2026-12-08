namespace Lait.Runtime;

/// <summary>Тип значения. Тип массива хранит тип его элементов.</summary>
public sealed record ValueType(string Name, ValueType? ElementType = null)
{
    public static readonly ValueType Void = new("void");
    public static readonly ValueType Int = new("int");
    public static readonly ValueType Float = new("float");
    public static readonly ValueType Bool = new("bool");
    public static readonly ValueType String = new("string");

    /// <summary>Тип элемента пустого литерала до сопоставления с конкретным массивом.</summary>
    public static readonly ValueType Unspecified = new("?");

    public ValueType ArrayOf() => new(Name + "[]", this);

    public string GetName() => Name;

    public bool Equals(ValueType? other) => other is not null && Name == other.Name;

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Name);
}