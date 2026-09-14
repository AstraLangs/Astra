namespace Astra.Objects.Parser.Types;

public class PointerType(TypeBase? elementType): TypeBase
{
    public TypeBase? ElementType = elementType;
}