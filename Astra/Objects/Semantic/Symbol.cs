namespace Astra.Objects.Semantic;

public class Symbol(string name, SymbolKind kind)
{
    public string Name = name;
    public SymbolKind Kind = kind;
}

public enum SymbolKind
{
    Module,
    Struct,
    Entity,
    Enum,
    Function,
    Variable,
    Parameter,
    Field
}