using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Types;

namespace Astra.Objects.Semantic;

public class FunctionSymbol(string name, TypeBase returnType, List<ParameterSymbol> parameters, SourceSpan span) : Symbol(name, SymbolKind.Function, span)
{
    public TypeBase ReturnType = returnType;
    public List<ParameterSymbol> Parameters = parameters;
}