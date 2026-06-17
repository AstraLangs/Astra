namespace Astra.Objects.Types;

public class ArrayType(TypeBase elementType, int? arraySize = null): TypeBase
{
    public TypeBase elementType = elementType;
    public int? arraySize = arraySize;
}