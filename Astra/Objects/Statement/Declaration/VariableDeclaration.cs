namespace Astra.Objects.Statement.Declaration;

public class VariableDeclaration(VariableType variableType, string name, object value) : DeclarationBase
{
    VariableType variableType = variableType;
    string name = name;
    object value = value;
}

public enum VariableType : byte
{
    Integer,
    String,
    Boolean,
    Float,
    Character,
    Undefined
}