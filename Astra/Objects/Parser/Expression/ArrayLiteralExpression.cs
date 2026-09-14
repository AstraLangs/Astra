namespace Astra.Objects.Parser.Expression;

public class ArrayLiteralExpression(List<ExpressionBase> elements, SourceSpan span) : ExpressionBase(span)
{
    public List<ExpressionBase> Elements = elements;
}