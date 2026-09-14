using Astra.Objects.Parser.Types;

namespace Astra.Objects.Semantic;

public class ParameterSymbol(string name, TypeBase type) : Symbol(name, SymbolKind.Parameter)
{
    public TypeBase Type = type;
}