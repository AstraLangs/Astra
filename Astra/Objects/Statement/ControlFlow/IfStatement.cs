using Astra.Objects.Expression;

namespace Astra.Objects.Statement.ControlFlow;

public class IfStatement(ExpressionBase condition, BlockStatement body, StatementBase? elseStatement, SourceSpan span) : StatementBase(span)
{
    public ExpressionBase Condition = condition;
    public StatementBase Body = body;
    public StatementBase ElseStatement = elseStatement;
}