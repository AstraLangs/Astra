using Astra.Objects.Parser.Types;

namespace Astra.Objects.Parser.Statement.Declaration;

public class VariableDeclaration(TypeBase? variableType, string name, object value, List<ModifierKind> modifiers, SourceSpan span) : DeclarationBase(span, modifiers)
{
    public TypeBase? VariableType = variableType;
    public string Name = name;
    public object Value = value;
}