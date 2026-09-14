using Astra.Objects.Parser.Expression;

namespace Astra.Objects.Parser.Types;

public class ArrayType(TypeBase? elementType, ExpressionBase? arraySize = null): TypeBase
{
    public TypeBase? ElementType = elementType;
    public ExpressionBase? ArraySize = arraySize;
}