using Astra.Objects.Types;

namespace Astra.Objects.Statement.Declaration;

public class VariableDeclaration(TypeBase variableType, string name, object value, SourceSpan span) : DeclarationBase(span)
{
    public TypeBase VariableType = variableType;
    public string Name = name;
    public object Value = value;
}