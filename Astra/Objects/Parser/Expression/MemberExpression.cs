namespace Astra.Objects.Parser.Expression;

public class MemberExpression(ExpressionBase obj, string member, SourceSpan span) : ExpressionBase(span)
{
    public ExpressionBase Object = obj;
    public string Member = member;
}