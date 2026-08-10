using Astra.Objects.Expression;
using Astra.Objects.Statement.Declaration;
using Astra.Objects.Types;

namespace Astra.Objects;

public class Parameter(TypeBase? type, string identifier, SourceSpan span, ExpressionBase expression = null) : AstNode(span)
{
    public TypeBase? Type = type;
    public string Identifier = identifier;
    public ExpressionBase? Expression =  expression;
}