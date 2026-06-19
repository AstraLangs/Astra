using Astra.Objects.Expression;

namespace Astra.Objects.Statement;

public class ExpressionStatement(ExpressionBase expression, SourceSpan span) : StatementBase(span)
{
    public ExpressionBase Expression = expression;
}