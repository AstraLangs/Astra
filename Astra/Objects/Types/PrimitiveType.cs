namespace Astra.Objects.Types;

public class PrimitiveType(PrimitiveTypeKind typeKind) : TypeBase
{
    public PrimitiveTypeKind TypeKind = typeKind;
}

public enum PrimitiveTypeKind : byte
{
    String,
    Boolean,
    Float,
    Integer,
    Character,
    Void,
    Byte,
    Undefined
}