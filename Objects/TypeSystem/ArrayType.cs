using Astra.Objects.Parser.Expression;

namespace Astra.Objects.TypeSystem;

public class ArrayType(TypeBase? baseType, ExpressionBase? arraySize = null): TypeBase
{
    public TypeBase? BaseType = baseType;
    public ExpressionBase? ArraySize = arraySize;
}