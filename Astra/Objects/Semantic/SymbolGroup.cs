namespace Astra.Objects.Semantic;

public class SymbolGroup(string name)
{
    public string Name = name;
    public List<Symbol> Symbols = [];
}