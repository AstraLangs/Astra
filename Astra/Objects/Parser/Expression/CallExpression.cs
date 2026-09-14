namespace Astra.Objects.Parser.Expression;

public class CallExpression(ExpressionBase obj, List<ExpressionBase> args, SourceSpan span) : ExpressionBase(span)
{
    public ExpressionBase Object = obj;
    public List<ExpressionBase> Args = args;
}