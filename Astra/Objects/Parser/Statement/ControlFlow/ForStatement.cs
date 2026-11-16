using Astra.Objects.Parser.Expression;
using Astra.Objects.Semantic;

namespace Astra.Objects.Parser.Statement.ControlFlow;

public class ForStatement(AstNode? initializer, ExpressionBase? condition, ExpressionBase? increment, BlockStatement body, SourceSpan span) : StatementBase(span)
{
    public AstNode? Initializer = initializer;
    public ExpressionBase? Condition = condition;
    public ExpressionBase? Increment = increment;
    public BlockStatement Body = body;
    public Scope Scope;
}