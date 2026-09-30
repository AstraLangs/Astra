namespace Astra.Objects.Parser.Types;

public class PointerType(TypeBase? baseType): TypeBase
{
    public TypeBase? BaseType = baseType;
}