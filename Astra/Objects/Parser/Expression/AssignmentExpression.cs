using Astra.Objects.Enums;

namespace Astra.Objects.Parser.Expression;

public class AssignmentExpression(ExpressionBase obj, ExpressionBase value, BinaryOperator op, SourceSpan span) : ExpressionBase(span)
{
    public ExpressionBase Object = obj;
    public ExpressionBase Value = value;
    public BinaryOperator Operator = op;
}