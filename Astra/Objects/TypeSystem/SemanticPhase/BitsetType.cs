using Astra.Objects.Semantic;
using Astra.Objects.Semantic.Symbols;
using Newtonsoft.Json;

namespace Astra.Objects.TypeSystem.SemanticPhase;

public class BitsetType(BitsetSymbol symbol) : TypeBase
{
    [JsonIgnore]
    public BitsetSymbol Symbol = symbol;
    public string Name => Symbol.Name;
}