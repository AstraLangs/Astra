using Astra.Objects.Enums;

namespace Astra.Objects.Parser.Statement.Declaration;

public class EnumDeclaration(string name, List<EnumMember> members, List<ModifierKind> modifiers, SourceSpan span) : DeclarationBase(span, modifiers)
{
    public string Name = name;
    public List<EnumMember> Members = members;
}