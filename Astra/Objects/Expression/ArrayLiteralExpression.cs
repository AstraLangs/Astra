namespace Astra.Objects.Expression;

public class ArrayLiteralExpression(List<ExpressionBase> elements, SourceSpan span) : ExpressionBase(span)
{
    public List<ExpressionBase> Elements = elements;
}