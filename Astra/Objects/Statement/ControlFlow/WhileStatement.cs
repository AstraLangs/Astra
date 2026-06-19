using Astra.Objects.Expression;

namespace Astra.Objects.Statement.ControlFlow;

public class WhileStatement(ExpressionBase condition, BlockStatement body, SourceSpan span) : StatementBase(span)
{
    public ExpressionBase Condition = condition;
    public BlockStatement Body = body;
}