namespace Astra.Objects.Statement.Declaration;

public class StructDeclaration(string name, List<StructField> fields, List<ModifierKind> modifiers, SourceSpan span) : DeclarationBase(modifiers, span)
{
    public string Name = name;
    public List<StructField> Fields = fields;
}