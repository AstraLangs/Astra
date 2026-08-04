using Astra.Objects.Types;

namespace Astra.Objects.Expression;

public class TypeExpression(TypeBase type, SourceSpan span) : ExpressionBase(span)
{
    public TypeBase Type = type;
}