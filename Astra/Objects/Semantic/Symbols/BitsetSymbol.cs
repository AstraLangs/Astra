using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class BitsetSymbol(string name, Scope scope, List<BitsetMemberSymbol> members, List<ModifierKind> modifiers, SourceSpan span) : Symbol(name, SymbolKind.Enum, span)
{
    public Scope Scope = scope;
    public List<BitsetMemberSymbol> Members = members;
    public List<ModifierKind> Modifiers = modifiers;
}