using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic.Symbols;

public class BitsetMemberSymbol(string name, bool value, SourceSpan span) : SymbolBase(name, SymbolKind.BitsetMember, span)
{
    public bool Value = value;
}