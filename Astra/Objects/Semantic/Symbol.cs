using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class Symbol(string name, SymbolKind kind, SourceSpan span = null)
{
    public string Name = name;
    public SymbolKind Kind = kind;
    public SourceSpan? Span = span;
}

public enum SymbolKind
{
    Module,
    Struct,
    Entity,
    Interface,
    Enum,
    EnumMember,
    Function,
    Variable,
    Parameter,
    Field,
    GenericParameter,
}