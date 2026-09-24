namespace Astra.Objects.Parser;

public class EnumMember(string name, int? value) : AstNode
{
    public string Name = name;
    public int? Value = value;
}