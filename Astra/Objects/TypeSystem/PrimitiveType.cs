using Astra.Objects.Enums;

namespace Astra.Objects.TypeSystem;

public class PrimitiveType(PrimitiveTypeKind typeKind) : TypeBase
{
    public PrimitiveTypeKind TypeKind = typeKind;
}