using Astra.Objects.Semantic;

namespace Astra.Objects.Parser.Types.SemanticPhase;

public class InterfaceType(InterfaceSymbol symbol) : TypeBase
{
    public InterfaceSymbol Symbol = symbol;
}