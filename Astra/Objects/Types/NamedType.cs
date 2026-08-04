namespace Astra.Objects.Types;

public class NamedType(string name) : TypeBase
{
    public string Name = name;
    
    public static HashSet<string> NamedTypes =
    [
        "int",
        "str",
        "bool",
        "float",
        "char"
    ];
}