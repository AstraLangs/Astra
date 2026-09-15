using Astra.Objects.Compiler;
using Astra.Objects.Parser.Types;

namespace Astra.Objects.Semantic;

public class Scope(Scope? parent, ConsoleLogger logger)
{
    public Scope? Parent = parent;
    
    private Dictionary<string, SymbolGroup> _symbols = new();

    public void Declare(Symbol symbol)
    {
        if (_symbols.TryGetValue(symbol.Name, out var group))
        {
            if (symbol is not FunctionSymbol || group.Symbols.Any(s => s is not FunctionSymbol))
                logger.Report(DiagnosticSeverity.Error, $"Symbol {symbol.Name} is already declared", symbol.Span);
            if (group.Symbols.OfType<FunctionSymbol>().Any(s => SameSignature(s, (FunctionSymbol)symbol)))
                logger.Report(DiagnosticSeverity.Error, $"Symbol {symbol.Name} is already declared with same signature", symbol.Span);
        }
        else
        {
            group = new SymbolGroup(symbol.Name);
            _symbols.Add(symbol.Name, group);
        }
        
        group.Symbols.Add(symbol);
    }

    public SymbolGroup? Lookup(string name) => LookupLocal(name) ?? Parent?.Lookup(name);
    
    public SymbolGroup? LookupLocal(string name) => _symbols.GetValueOrDefault(name);

    private bool SameSignature(FunctionSymbol s1, FunctionSymbol s2)
    {
        if (s1.Parameters.Count != s2.Parameters.Count)
            return false;
        return !s1.Parameters.Where((t, i) => !SameType(t.Type, s2.Parameters[i].Type)).Any();
    }

    private bool SameType(TypeBase t1, TypeBase t2) => t1 == t2;
}