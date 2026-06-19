using Astra.Objects.Expression;
using Astra.Objects.Statement.Declaration;
using Astra.Objects.Types;

namespace Astra.Objects;

public class StructField(TypeBase type, string identifier)
{
    public TypeBase Type = type;
    public string Identifier = identifier;
}