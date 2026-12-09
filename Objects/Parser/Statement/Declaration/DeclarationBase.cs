using Astra.Objects.Enums;

namespace Astra.Objects.Parser.Statement.Declaration;

public class DeclarationBase(SourceSpan span, List<ModifierKind> modifiers = null) : StatementBase(span)
{
    public List<ModifierKind> Modifiers = modifiers;
}