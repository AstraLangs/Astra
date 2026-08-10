namespace Astra.Objects.Expression;

public class LiteralExpression(object value, SourceSpan span) : ExpressionBase(span)
{
    public object Value = value;
}