namespace Astra.Objects.Statement.Declaration;

public class EnumDeclaration(string name, List<EnumValue> values, List<ModifierKind> modifiers, SourceSpan span) : DeclarationBase(modifiers, span)
{
    public string Name = name;
    public List<EnumValue> Values = values;
}

public class EnumValue(string name, int? value)
{
    public string Name = name;
    public int? Value = value;
}