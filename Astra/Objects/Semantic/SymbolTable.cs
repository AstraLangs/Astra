using Astra.Objects.Semantic.Symbols;

namespace Astra.Objects.Semantic;

public class SymbolTable
{
    public Dictionary<string, ModuleSymbol> _modules = [];

    public void Add(ModuleSymbol symbol) => _modules.Add(symbol.Name, symbol);

    public ModuleSymbol GetModule(string name) => _modules.GetValueOrDefault(name);
    
    public List<ModuleSymbol> GetAllModules() => _modules.Values.ToList();
}