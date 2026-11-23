using Astra.Objects.TypeSystem;

namespace Astra.Objects.Parser.Expression;

public class ExpressionBase(SourceSpan span) : AstNode(span)
{
    public TypeBase? ResolvedType { get; set; }
}