using Astra.Objects.Compiler;
using Astra.Objects.Parser;
using Astra.Objects.Semantic;

namespace Astra.Objects.Backend;

public class BackendContext
{
    public SemanticResult SemanticResult  { get; set; }
    public CompilerOptions CompilerOptions  { get; set; }
    public ConsoleLogger ConsoleLogger { get; set; }
}