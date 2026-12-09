using Astra.Objects.Enums;

namespace Astra.Objects.Semantic.Symbols;

public class ImportSymbol(string name, ModuleSymbol module) : SymbolBase(name, SymbolKind.Import)
{
    public ModuleSymbol Module = module;

    public Dictionary<string, SymbolGroup> Imports;
    
    public SymbolGroup GetImportSymbol(string name) => Imports.GetValueOrDefault(name);
    public SymbolGroup GetSymbol(string name) => Module.Scope.LookupLocal(name);
}