namespace Astra.Objects.Parser;

public class BitsetMember(string name, bool value, SourceSpan span) : AstNode(span)
{
    public string Name = name;
    public bool Value = value;
}