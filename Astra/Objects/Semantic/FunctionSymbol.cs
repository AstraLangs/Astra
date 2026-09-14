using Astra.Objects.Parser.Types;

namespace Astra.Objects.Semantic;

public class FunctionSymbol(string name, TypeBase returnType, List<ParameterSymbol> parameters) : Symbol(name, SymbolKind.Function)
{
    public TypeBase ReturnType = returnType;
    public List<ParameterSymbol> Parameters = parameters;
}