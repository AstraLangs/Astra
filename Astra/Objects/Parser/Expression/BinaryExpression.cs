using Astra.Objects.Enums;

namespace Astra.Objects.Parser.Expression;

public class BinaryExpression(ExpressionBase left, ExpressionBase right, BinaryOperator op, SourceSpan span) : ExpressionBase(span)
{
    public ExpressionBase Left = left;
    public ExpressionBase Right = right;
    public BinaryOperator Operator = op;
}