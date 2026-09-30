using Astra.Objects.Enums;
using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class ModuleSymbol(string name, Scope scope) : SymbolBase(name, SymbolKind.Module)
{
    public Scope Scope = scope;
}