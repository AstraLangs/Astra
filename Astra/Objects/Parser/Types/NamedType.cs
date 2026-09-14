namespace Astra.Objects.Parser.Types;

public class NamedType(string name) : TypeBase
{
    public string Name = name;
}