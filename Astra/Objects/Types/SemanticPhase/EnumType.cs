using Astra.Objects.Semantic;

namespace Astra.Objects.Parser.Types.SemanticPhase;

public class EnumType(EnumSymbol symbol) : TypeBase
{
    public EnumSymbol Symbol = symbol;
}