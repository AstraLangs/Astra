using Newtonsoft.Json;
using Astra.Objects.Semantic;
using Astra.Objects.TypeSystem;

namespace Astra.Objects.Parser.Expression;

public class MemberExpression(ExpressionBase obj, string member, SourceSpan span) : ExpressionBase(span)
{
    public ExpressionBase Object = obj;
    public string Member = member;
    
    [JsonIgnore]
    public SymbolGroup? ResolvedSymbol { get; set; }
    
    [JsonIgnore]
    public TypeBase? ObjectType { get; set; }
}