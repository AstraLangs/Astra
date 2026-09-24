namespace Astra.Objects.Parser;

public class EnumMember(string name, int? value, SourceSpan span) : AstNode(span)
{
    public string Name = name;
    public int? Value = value;
}