using Astra.Objects.Enums;

namespace Astra.Objects.Parser.Types;

public class PrimitiveType(PrimitiveTypeKind typeKind) : TypeBase
{
    public PrimitiveTypeKind TypeKind = typeKind;
}