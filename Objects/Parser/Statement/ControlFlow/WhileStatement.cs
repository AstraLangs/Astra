using Astra.Objects.Parser.Expression;

namespace Astra.Objects.Parser.Statement.ControlFlow;

public class WhileStatement(ExpressionBase condition, BlockStatement body, SourceSpan span) : StatementBase(span)
{
    public ExpressionBase Condition = condition;
    public BlockStatement Body = body;
}