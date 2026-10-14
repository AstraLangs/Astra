using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class BitsetSymbol(string name, Scope scope, List<ModifierKind> modifiers, SourceSpan span) : SymbolBase(name, SymbolKind.Bitset, span)
{
    public Scope Scope = scope;
    public List<ModifierKind> Modifiers = modifiers;
}