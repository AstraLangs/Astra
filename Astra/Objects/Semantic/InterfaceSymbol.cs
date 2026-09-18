using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class InterfaceSymbol(string name, List<FieldSymbol> fields, List<FunctionSymbol> methods, List<ModifierKind> modifiers, SourceSpan span) : Symbol(name, SymbolKind.Interface, span)
{
    public List<FieldSymbol> Fields = fields;
    public List<FunctionSymbol> Methods = methods;
    public List<ModifierKind> Modifiers = modifiers;
}