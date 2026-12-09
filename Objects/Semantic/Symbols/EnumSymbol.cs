using Astra.Objects.Enums;
using Astra.Objects.Interfaces;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic.Symbols;

public class EnumSymbol(string name, Scope scope, int memberCount, List<ModifierKind> modifiers, SourceSpan span) : SymbolBase(name, SymbolKind.Enum, span), IScopedSymbol
{
    public Scope Scope { get; set; } = scope;
    public int MemberCount = memberCount;
    public List<ModifierKind> Modifiers = modifiers;
}