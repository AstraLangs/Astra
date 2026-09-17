namespace Astra.Objects.Parser.Statement.Declaration;

public class EnumDeclaration(string name, List<EnumValue> values, List<ModifierKind> modifiers, SourceSpan span) : DeclarationBase(span, modifiers)
{
    public string Name = name;
    public List<EnumValue> Values = values;
}