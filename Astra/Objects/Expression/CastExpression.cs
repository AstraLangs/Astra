using Astra.Objects.Types;

namespace Astra.Objects.Expression;

public class CastExpression(TypeBase type, ExpressionBase value, SourceSpan span) : ExpressionBase(span)
{
    public TypeBase Type = type;
    public ExpressionBase Value = value;
}