namespace Astra.Objects.Parser;

public class BitsetMember(string name, bool value) : AstNode
{
    public string Name = name;
    public bool Value = value;
}