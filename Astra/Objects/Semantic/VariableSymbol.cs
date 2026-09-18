using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Types;

namespace Astra.Objects.Semantic;

public class VariableSymbol(string name, TypeBase type, List<ModifierKind> modifiers, SourceSpan span) : Symbol(name, SymbolKind.Variable, span)
{
    public TypeBase Type = type;
    public List<ModifierKind> Modifiers = modifiers;
}