using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class InterfaceSymbol(string name, Scope scope, List<ModifierKind> modifiers, SourceSpan span) : SymbolBase(name, SymbolKind.Interface, span)
{
    public Scope Scope = scope;
    public List<ModifierKind> Modifiers = modifiers;
}