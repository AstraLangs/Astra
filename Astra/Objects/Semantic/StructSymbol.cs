using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class StructSymbol(string name, List<FieldSymbol> fields, List<ModifierKind> modifiers, SourceSpan span) : Symbol(name, SymbolKind.Struct, span)
{
    public List<FieldSymbol> Fields = fields;
    public List<ModifierKind> Modifiers = modifiers;
}