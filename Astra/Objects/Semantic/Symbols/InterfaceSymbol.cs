using Astra.Objects.Enums;
using Astra.Objects.Interfaces;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic.Symbols;

public class InterfaceSymbol(string name, Scope scope, List<ModifierKind> modifiers, SourceSpan span) : SymbolBase(name, SymbolKind.Interface, span), IScopedSymbol
{
    public Scope Scope { get; set; } = scope;
    public List<ModifierKind> Modifiers = modifiers;
}