using Astra.Objects.Parser.Expression;

namespace Astra.Objects.Parser.Statement.ControlFlow;

public class IfStatement(ExpressionBase condition, BlockStatement body, StatementBase? elseStatement, SourceSpan span) : StatementBase(span)
{
    public ExpressionBase Condition = condition;
    public BlockStatement Body = body;
    public StatementBase? ElseStatement = elseStatement;
}