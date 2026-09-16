using Astra.Objects.Parser;
using Astra.Objects.Semantic;

namespace Astra;

public class SemanticAnalyzer(List<AstNode> ast, ConsoleLogger logger)
{
    private List<AstNode> _ast = ast;
    
    private Scope _globalScope = new(null, logger);

    public void Analyze()
    {
        //CollectDeclarations(_ast);
        //AnalyzeDeclarations(_ast)
    }
}