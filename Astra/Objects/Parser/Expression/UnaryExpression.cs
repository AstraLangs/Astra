using Astra.Objects.Enums;

namespace Astra.Objects.Parser.Expression;

public class UnaryExpression(UnaryOperator op, ExpressionBase operand, UnaryPosition position, SourceSpan span) : ExpressionBase(span)
{
    public UnaryOperator Operator = op;
    public ExpressionBase Operand = operand;
    public UnaryPosition Position = position;
}