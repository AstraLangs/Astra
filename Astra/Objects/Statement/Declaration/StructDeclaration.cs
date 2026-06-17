namespace Astra.Objects.Statement.Declaration;

public class StructDeclaration(string name, List<Parameter> fields) : DeclarationBase
{
    public string name = name;
    public List<Parameter> fields;
}