namespace Astra.Objects.Semantic;

public class EntitySymbol(string name, List<FieldSymbol>? fields, List<FunctionSymbol>? methods) : Symbol(name, SymbolKind.Entity)
{
    public List<FieldSymbol>? Fields = fields;
    public List<FunctionSymbol>? Methods = methods;
}