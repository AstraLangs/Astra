namespace Astra.Objects.Parser.Expression;

public class LiteralExpression(object value, LiteralKind kind, SourceSpan span) : ExpressionBase(span)
{
    public object Value = value;
    public LiteralKind Kind = kind;
}

public enum LiteralKind : byte
{
    Integer,
    Float,
    String,
    Character,
    Boolean,
    Null
}