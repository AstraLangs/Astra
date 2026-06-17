namespace Astra.Objects.Statement.ControlFlow;

public class BlockStatement (List<AstNode> statements) : StatementBase
{
    public List<AstNode> statements = statements;
}