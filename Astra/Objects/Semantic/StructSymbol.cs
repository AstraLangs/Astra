namespace Astra.Objects.Semantic;

public class StructSymbol(string name, List<FieldSymbol> fields, List<FunctionSymbol> methods) : Symbol(name, SymbolKind.Struct)
{
    public List<FieldSymbol> Fields = fields;
    public List<FunctionSymbol> Methods = methods;
}