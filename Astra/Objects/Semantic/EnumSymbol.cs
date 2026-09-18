using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class EnumSymbol(string name, List<EnumMemberSymbol> members, List<ModifierKind> modifiers, SourceSpan span) : Symbol(name, SymbolKind.Enum, span)
{
    public List<EnumMemberSymbol> Members = members;
    public List<ModifierKind> Modifiers = modifiers;
}