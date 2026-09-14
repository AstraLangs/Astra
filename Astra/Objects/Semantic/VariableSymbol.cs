using Astra.Objects.Parser.Types;

namespace Astra.Objects.Semantic;

public class VariableSymbol(string name, TypeBase type) : Symbol(name, SymbolKind.Variable)
{
    public TypeBase Type = type;
}