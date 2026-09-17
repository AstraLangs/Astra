using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class GenericParameterSymbol(string name, SourceSpan span) : Symbol(name, SymbolKind.GenericParameter, span)
{
    
}