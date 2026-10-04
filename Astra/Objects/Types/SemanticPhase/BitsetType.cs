using Astra.Objects.Semantic;

namespace Astra.Objects.Parser.Types.SemanticPhase;

public class BitsetType(BitsetSymbol symbol) : TypeBase
{
    public BitsetSymbol Symbol = symbol;
}