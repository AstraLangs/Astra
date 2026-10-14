using Astra.Objects.TypeSystem;

namespace Astra.Objects.Parser.Expression;

public class TypeExpression(TypeBase type, SourceSpan span) : ExpressionBase(span)
{
    public TypeBase Type = type;
}