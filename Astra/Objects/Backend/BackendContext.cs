using Astra.Objects.Compiler;
using Astra.Objects.Parser;

namespace Astra.Objects.Backend;

public class BackendContext
{
    public ProgramNode ProgramNode  { get; set; }
    public CompilerOptions CompilerOptions  { get; set; }
    public ConsoleLogger ConsoleLogger { get; set; }
}