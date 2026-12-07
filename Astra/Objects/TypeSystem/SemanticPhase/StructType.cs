using Newtonsoft.Json;
using Astra.Objects.Semantic;
using Astra.Objects.Semantic.Symbols;

namespace Astra.Objects.TypeSystem.SemanticPhase;

public class StructType(StructSymbol symbol) : TypeBase
{
    [JsonIgnore]
    public StructSymbol Symbol = symbol;
    public string Name => Symbol.Name;
}