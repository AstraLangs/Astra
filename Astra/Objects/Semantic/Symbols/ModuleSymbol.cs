using Astra.Objects.Enums;
using Astra.Objects.Interfaces;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class ModuleSymbol(string name, Scope scope) : SymbolBase(name, SymbolKind.Module), IScopedSymbol
{
    public Scope Scope { get; set; } = scope;
    public List<ImportSymbol> Imports;
    
    public ImportSymbol? GetImport(string name) => Imports.FirstOrDefault(i => i.Name == name);

    public SymbolGroup GetSymbolGroupInImport(string name)
    {
        ImportSymbol importSymbol = Imports.FirstOrDefault(i => i.Module.Scope.Lookup(name) != null);
        return importSymbol == null ? null : importSymbol.GetSymbol(name);
    }
}