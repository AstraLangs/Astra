using Astra.Objects.Parser.Types;

namespace Astra.Objects.Parser.Expression;

public class CastExpression(TypeBase type, ExpressionBase value, SourceSpan span) : ExpressionBase(span)
{
    public TypeBase Type = type;
    public ExpressionBase Value = value;
}