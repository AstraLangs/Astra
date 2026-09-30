using Astra.Objects.Semantic;

namespace Astra.Objects.Parser.Types.SemanticPhase;

public class EntityType(EntitySymbol symbol) : TypeBase
{
    public EntitySymbol Symbol = symbol;
}