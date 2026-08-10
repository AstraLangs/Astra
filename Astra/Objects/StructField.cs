using Astra.Objects.Expression;
using Astra.Objects.Statement.Declaration;
using Astra.Objects.Types;

namespace Astra.Objects;

public class StructField(List<ModifierKind> modifiers, TypeBase? type, string identifier)
{
    public List<ModifierKind> Modifiers = modifiers;
    public TypeBase? Type = type;
    public string Identifier = identifier;
}