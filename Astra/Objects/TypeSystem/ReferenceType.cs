namespace Astra.Objects.TypeSystem;

public class ReferenceType(TypeBase? baseType): TypeBase
{
    public TypeBase? BaseType = baseType;
}