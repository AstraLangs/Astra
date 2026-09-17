using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Types;

namespace Astra.Objects.Semantic;

public class EnumMemberSymbol(string name, TypeBase type, object value, SourceSpan span) : Symbol(name, SymbolKind.EnumMember, span)
{
    public TypeBase Type = type;
    public object Value = value;
}