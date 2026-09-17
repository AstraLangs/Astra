using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class InterfaceSymbol(string name, List<FieldSymbol> fields, List<FunctionSymbol> methods, SourceSpan span) : Symbol(name, SymbolKind.Interface, span)
{
    public List<FieldSymbol> Fields = fields;
    public List<FunctionSymbol> Methods = methods;
}