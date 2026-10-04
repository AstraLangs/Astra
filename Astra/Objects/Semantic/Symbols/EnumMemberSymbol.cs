using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Types;

namespace Astra.Objects.Semantic;

public class EnumMemberSymbol(string name, int? value, SourceSpan span) : SymbolBase(name, SymbolKind.EnumMember, span)
{
    public int? Value = value;
}