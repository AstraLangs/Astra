namespace Astra.Objects.Expression;

public class IndexExpression(ExpressionBase obj, ExpressionBase index, SourceSpan span) : ExpressionBase(span)
{
    public ExpressionBase Object = obj;
    public ExpressionBase Index = index;
}