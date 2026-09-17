using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Types;

namespace Astra.Objects.Semantic;

public class FieldSymbol(string name, TypeBase type, SourceSpan span) : Symbol(name, SymbolKind.Field, span)
{
    public TypeBase Type = type;
}