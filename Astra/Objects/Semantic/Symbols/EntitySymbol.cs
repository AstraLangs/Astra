using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class EntitySymbol(string name, Scope scope, List<ModifierKind> modifiers, SourceSpan span) : SymbolBase(name, SymbolKind.Entity, span)
{
    public Scope Scope = scope;
    public List<ModifierKind> Modifiers = modifiers;
    public EntitySymbol? BaseEntity = null;
    public List<InterfaceSymbol> Interfaces { get; } = [];
}