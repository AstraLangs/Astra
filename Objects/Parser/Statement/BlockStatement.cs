using Astra.Objects.Semantic;

namespace Astra.Objects.Parser.Statement;

public class BlockStatement (List<AstNode> statements, SourceSpan span) : StatementBase(span)
{
    public List<AstNode> Statements = statements;
    
    public Scope Scope { get; set; }
}