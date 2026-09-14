using Astra.Objects.Parser.Expression;

namespace Astra.Objects.Parser.Statement.ControlFlow;

public class ForStatement(AstNode? initializer, ExpressionBase? condition, ExpressionBase? increment, StatementBase body, SourceSpan span) : StatementBase(span)
{
    public AstNode? Initializer = initializer;
    public ExpressionBase? Condition = condition;
    public ExpressionBase? Increment = increment;
    public StatementBase Body = body;
}