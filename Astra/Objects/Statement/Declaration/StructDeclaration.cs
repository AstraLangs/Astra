namespace Astra.Objects.Statement.Declaration;

public class StructDeclaration(string name, List<StructField> fields, SourceSpan span) : DeclarationBase(span)
{
    public string Name = name;
    public List<StructField> Fields = fields;
}