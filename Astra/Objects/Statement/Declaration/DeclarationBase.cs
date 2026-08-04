namespace Astra.Objects.Statement.Declaration;

public class DeclarationBase(List<ModifierKind> modifiers, SourceSpan span) : StatementBase(span)
{
    public List<ModifierKind> Modifiers = modifiers;

}