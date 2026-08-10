namespace Astra.Objects.Types;

public class PointerType(TypeBase? elementType): TypeBase
{
    public TypeBase? ElementType = elementType;
}