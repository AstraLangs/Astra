namespace Astra.Objects.TypeSystem;

public class PointerType(TypeBase? baseType): TypeBase
{
    public TypeBase? BaseType = baseType;
}