using Astra.Objects.Expression;
using Astra.Objects.Types;

namespace Astra.Objects.Statement.ControlFlow;

public class ForeachStatement(TypeBase? type, string identifier, ExpressionBase collection, BlockStatement body, SourceSpan span) : StatementBase(span)
{
    public TypeBase? Type = type;
    public string Identifier = identifier;
    public ExpressionBase Collection = collection;
    public BlockStatement Body = body;
}