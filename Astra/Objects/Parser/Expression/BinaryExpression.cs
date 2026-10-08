using Astra.Objects.Enums;

namespace Astra.Objects.Parser.Expression;

public class BinaryExpression(BinaryOperator op, ExpressionBase left, ExpressionBase right, SourceSpan span) : ExpressionBase(span)
{
    public BinaryOperator Operator = op;
    public ExpressionBase Left = left;
    public ExpressionBase Right = right;
}