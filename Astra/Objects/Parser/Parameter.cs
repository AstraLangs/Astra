using Astra.Objects.Parser.Expression;
using Astra.Objects.Parser.Types;

namespace Astra.Objects.Parser;

public class Parameter(TypeBase? type, string identifier, SourceSpan span, ExpressionBase expression = null) : AstNode(span)
{
    public TypeBase? Type = type;
    public string Identifier = identifier;
    public ExpressionBase? Expression =  expression;
}