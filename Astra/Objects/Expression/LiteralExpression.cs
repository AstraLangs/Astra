namespace Astra.Objects.Expression;

public class LiteralExpression(string value, SourceSpan span) : ExpressionBase(span)
{
    public string Value = value;
}