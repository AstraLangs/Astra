using Astra.Objects.Enums;
using Astra.Objects.Parser.Expression;
using Astra.Objects.TypeSystem;

namespace Astra.Objects.Parser.Statement.Declaration;

public class VariableDeclaration(TypeBase? type, string name, ExpressionBase expression, List<ModifierKind> modifiers, SourceSpan span) : DeclarationBase(span, modifiers)
{
    public TypeBase? Type = type;
    public string Name = name;
    public ExpressionBase Expression = expression;
}