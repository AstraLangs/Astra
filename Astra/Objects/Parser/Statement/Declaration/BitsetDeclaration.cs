namespace Astra.Objects.Parser.Statement.Declaration;

public class BitsetDeclaration(string name, List<BitsetMember> fields, List<ModifierKind> modifiers, SourceSpan span) : DeclarationBase(span, modifiers)
{
    public string Name = name;
    public List<BitsetMember> Fields = fields;
}