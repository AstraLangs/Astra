namespace Astra.Objects.Parser.Expression;

public class IdentifierExpression(string name, SourceSpan span) : ExpressionBase(span)
{
    public string Name = name;
}