using Astra.Objects.Parser;
using Astra.Objects.Semantic;

namespace Astra.Stages;

public class SemanticAnalyzer(ProgramNode mergedAst, ConsoleLogger logger)
{
    private SemanticResult _result;
    private List<Symbol> _symbols;
    
    private Scope _currentScope;

    public SemanticResult Analyze()
    {
        CollectDeclarations(mergedAst);
        ResolveTypes(mergedAst);
        
        return _result;
    }

    public void CollectDeclarations(ProgramNode mergedAst)
    {
        foreach (ModuleNode module in mergedAst.Modules)
        {
            ModuleSymbol moduleSymbol = new ModuleSymbol(module.Name, _currentScope);
        }
    }
    
    private void EnterScope() => _currentScope = new Scope(_currentScope, logger);
    
    private void ExitScope() => _currentScope = _currentScope.Parent ?? throw new InvalidOperationException("Cannot exit root scope");
}