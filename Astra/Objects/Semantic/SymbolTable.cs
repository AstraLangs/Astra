namespace Astra.Objects.Semantic;

public class SymbolTable
{
    private Dictionary<string, ModuleSymbol> _modules = [];

    public void Add(ModuleSymbol symbol) => _modules.Add(symbol.Name, symbol);

    public ModuleSymbol GetModule(string name) => _modules.GetValueOrDefault(name);
}