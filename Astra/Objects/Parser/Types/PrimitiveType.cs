namespace Astra.Objects.Parser.Types;

public class PrimitiveType(PrimitiveTypeKind typeKind) : TypeBase
{
    public PrimitiveTypeKind TypeKind = typeKind;
}

public enum PrimitiveTypeKind : byte
{
    Int,
    Int8,
    Int16,
    Int32,
    Int64,
    Int128,
    
    UInt,
    UInt8,
    UInt16,
    UInt32,
    UInt64,
    UInt128,
    
    Float32,
    Float64,
    
    String,
    Character,
    
    Boolean,
    Void,
    
    Undefined
}