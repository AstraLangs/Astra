namespace Astra.Objects.Statement.ControlFlow;

public class BlockStatement (List<AstNode> statements, SourceSpan span) : StatementBase(span)
{
    public List<AstNode> Statements = statements;
}