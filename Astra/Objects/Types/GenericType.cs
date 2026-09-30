namespace Astra.Objects.Parser.Types;

public class GenericType(TypeBase baseType, List<TypeBase> typeArguments) : TypeBase
{
    public TypeBase BaseType =  baseType;
    public List<TypeBase> TypeArguments = typeArguments;
}