using Astra.Objects.Semantic;
using Astra.Objects.Semantic.Symbols;
using Newtonsoft.Json;

namespace Astra.Objects.Parser.Expression;

public class CallExpression(ExpressionBase obj, List<ExpressionBase> args, SourceSpan span) : ExpressionBase(span)
{
    public ExpressionBase Object = obj;
    public List<ExpressionBase> Args = args;
    
    [JsonIgnore]
    public SymbolBase? ResolvedSymbol { get; set; }
}