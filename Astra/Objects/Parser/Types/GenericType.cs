namespace Astra.Objects.Parser.Types;

public class GenericType(string name, List<TypeBase> typeArguments) : TypeBase
{
    public string Name =  name;
    public List<TypeBase> TypeArguments = typeArguments;
}