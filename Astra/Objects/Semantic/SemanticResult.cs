using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class SemanticResult(ProgramNode program, SymbolTable symbols)
{
    public ProgramNode Program = program;
    public SymbolTable Symbols = symbols;
}