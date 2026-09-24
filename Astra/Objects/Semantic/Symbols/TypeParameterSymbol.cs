using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class TypeParameterSymbol(string name, SourceSpan span) : Symbol(name, SymbolKind.TypeParameter, span)
{
    
}