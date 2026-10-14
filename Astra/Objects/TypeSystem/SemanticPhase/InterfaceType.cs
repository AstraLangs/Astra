using Astra.Objects.Semantic;
using Newtonsoft.Json;

namespace Astra.Objects.TypeSystem.SemanticPhase;

public class InterfaceType(InterfaceSymbol symbol) : TypeBase
{
    [JsonIgnore]
    public InterfaceSymbol Symbol = symbol;
    public string Name => Symbol.Name;
}