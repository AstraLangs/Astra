namespace Astra.Objects.Parser.Expression.InterpolatedString;

public class ExpressionSegment(ExpressionBase expression) : InterpolatedStringSegment
{
    public ExpressionBase Expression = expression;
}