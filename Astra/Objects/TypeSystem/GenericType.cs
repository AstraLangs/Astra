namespace Astra.Objects.TypeSystem;

public class GenericType(TypeBase baseType, List<TypeBase> typeArguments) : TypeBase
{
    public TypeBase BaseType =  baseType;
    public List<TypeBase> TypeArguments = typeArguments;
}