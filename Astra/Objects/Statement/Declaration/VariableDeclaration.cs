using Astra.Objects.Types;

namespace Astra.Objects.Statement.Declaration;

public class VariableDeclaration(TypeBase variableType, string name, object value) : DeclarationBase
{
    public TypeBase variableType = variableType;
    public string name = name;
    public object value = value;
}