using Astra.Objects.Enums;
using Astra.Objects.Parser.Expression;
using Astra.Objects.TypeSystem;

namespace Astra.Objects.Parser;

public class Parameter(TypeBase? type, string identifier, List<ModifierKind> modifiers, SourceSpan span, ExpressionBase expression = null) : AstNode(span)
{
    public TypeBase? Type = type;
    public string Identifier = identifier;
    public List<ModifierKind> Modifiers = modifiers;
    public ExpressionBase? Expression =  expression;
}