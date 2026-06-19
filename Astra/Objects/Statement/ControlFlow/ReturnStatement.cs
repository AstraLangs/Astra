using Astra.Objects.Expression;

namespace Astra.Objects.Statement.ControlFlow;

public class ReturnStatement(ExpressionBase? expression, SourceSpan span) : StatementBase(span)
{
    public ExpressionBase? Expression = expression;
}