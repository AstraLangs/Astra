using Astra.Objects.Enums;
using Astra.Objects.Interfaces;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic.Symbols;

public class EntitySymbol(string name, Scope scope, List<ModifierKind> modifiers, SourceSpan span) : SymbolBase(name, SymbolKind.Entity, span), IScopedSymbol
{
    public Scope Scope { get; set; } = scope;
    public List<ModifierKind> Modifiers = modifiers;
    public EntitySymbol? BaseEntity = null;
    public List<InterfaceSymbol> Interfaces { get; } = [];
}