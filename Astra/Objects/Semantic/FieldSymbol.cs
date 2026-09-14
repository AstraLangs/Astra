using Astra.Objects.Parser.Types;

namespace Astra.Objects.Semantic;

public class FieldSymbol(string name, TypeBase type) : Symbol(name, SymbolKind.Field)
{
    public TypeBase Type = type;
}