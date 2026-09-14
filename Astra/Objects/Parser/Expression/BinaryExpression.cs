namespace Astra.Objects.Parser.Expression;

public class BinaryExpression(Token op, ExpressionBase left, ExpressionBase right, SourceSpan span) : ExpressionBase(span)
{
    public Token Operator = op;
    public ExpressionBase Left = left;
    public ExpressionBase Right = right;
}