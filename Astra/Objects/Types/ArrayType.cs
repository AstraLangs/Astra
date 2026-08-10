using Astra.Objects.Expression;

namespace Astra.Objects.Types;

public class ArrayType(TypeBase? elementType, ExpressionBase? arraySize = null): TypeBase
{
    public TypeBase? ElementType = elementType;
    public ExpressionBase? ArraySize = arraySize;
}