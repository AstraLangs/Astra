using Astra.Objects.Parser.Expression;

namespace Astra.Objects.Parser.Statement.ControlFlow;

public class ReturnStatement(ExpressionBase? expression, SourceSpan span) : StatementBase(span)
{
    public ExpressionBase? Expression = expression;
}