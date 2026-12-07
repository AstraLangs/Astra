using Astra.Objects.Semantic;
using Astra.Objects.Semantic.Symbols;
using Newtonsoft.Json;

namespace Astra.Objects.TypeSystem.SemanticPhase;

public class EntityType(EntitySymbol symbol) : TypeBase
{
    [JsonIgnore]
    public EntitySymbol Symbol = symbol;
    public string Name => Symbol.Name;
}