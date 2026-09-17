using Astra.Objects.Enums;

namespace Astra.Objects.Parser.Expression;

public class UnaryExpression(Token op, ExpressionBase operand, UnaryPosition position, SourceSpan span) : ExpressionBase(span)
{
    public Token Operator = op;
    public ExpressionBase Operand = operand;
    public UnaryPosition Position = position;
}