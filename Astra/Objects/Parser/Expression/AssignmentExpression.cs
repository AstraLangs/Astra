namespace Astra.Objects.Parser.Expression;

public class AssignmentExpression(ExpressionBase obj, ExpressionBase value, string op, SourceSpan span) : ExpressionBase(span)
{
    public ExpressionBase Object = obj;
    public ExpressionBase Value = value;
    public string Operator = op;
}