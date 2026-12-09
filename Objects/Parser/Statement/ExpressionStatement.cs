using Astra.Objects.Parser.Expression;

namespace Astra.Objects.Parser.Statement;

public class ExpressionStatement(ExpressionBase expression, SourceSpan span) : StatementBase(span)
{
    public ExpressionBase Expression = expression;
}