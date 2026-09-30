using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class BitsetMemberSymbol(string name, bool value, SourceSpan span) : SymbolBase(name, SymbolKind.EnumMember, span)
{
    public bool Value = value;
}