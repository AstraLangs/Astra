using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic.Symbols;

public class SymbolBase(string name, SymbolKind kind, SourceSpan span = null)
{
    public string Name = name;
    public SymbolKind Kind = kind;
    public SourceSpan? Span = span;
}