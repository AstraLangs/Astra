using Astra.Objects.Semantic;
using Astra.Objects.Semantic.Symbols;
using Newtonsoft.Json;

namespace Astra.Objects.TypeSystem.SemanticPhase;

public class EnumType(EnumSymbol symbol) : TypeBase
{
    [JsonIgnore]
    public EnumSymbol Symbol = symbol;
    public string Name => Symbol.Name;
}