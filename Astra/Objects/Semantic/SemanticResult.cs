using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class SemanticResult(ProgramNode program, List<Symbol> symbols)
{
    public ProgramNode Program = program;
    public List<Symbol> Symbols = symbols;
}