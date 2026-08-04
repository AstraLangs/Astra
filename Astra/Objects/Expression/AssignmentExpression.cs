namespace Astra.Objects.Expression;

public class AssignmentExpression(ExpressionBase obj, ExpressionBase value, SourceSpan span) : ExpressionBase(span)
{
    public ExpressionBase Object = obj;
    public ExpressionBase Value = value;
}