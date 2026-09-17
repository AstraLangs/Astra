using Astra.Objects.Enums;

namespace Astra.Objects.Parser.Expression;

public class LiteralExpression(object value, LiteralKind kind, SourceSpan span) : ExpressionBase(span)
{
    public object Value = value;
    public LiteralKind Kind = kind;
}