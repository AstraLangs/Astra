namespace Astra.Objects.Types;

public class ArrayType(TypeBase elementType, int? arraySize = null): TypeBase
{
    public TypeBase ElementType = elementType;
    public int? ArraySize = arraySize;
}