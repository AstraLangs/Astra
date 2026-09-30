using Astra.Objects.Semantic;

namespace Astra.Objects.Parser.Types.SemanticPhase;

public class StructType(StructSymbol symbol) : TypeBase
{
    public StructSymbol Symbol = symbol;
}