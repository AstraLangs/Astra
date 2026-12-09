namespace Astra.Objects.Parser.Expression;

public class StructLiteralExpression(List<ExpressionBase> elements, SourceSpan span) : ExpressionBase(span)
{
    public List<ExpressionBase> Elements = elements;
}