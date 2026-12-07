using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic.Symbols;

public class EnumMemberSymbol(string name, int? value, SourceSpan span) : SymbolBase(name, SymbolKind.EnumMember, span)
{
    public int? Value = value;
}