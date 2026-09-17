using Astra.Objects.Parser;
using Astra.Objects.Semantic;

namespace Astra;

public class SemanticAnalyzer(ProgramNode mergedAst, ConsoleLogger logger)
{
    private readonly ProgramNode ast;
    
    private Scope _globalScope = new(null, logger);

    public ProgramNode Analyze()
    {
        CollectDeclarations(mergedAst);
        AnalyzeDeclarations(mergedAst);
        
        return ast;
    }
}