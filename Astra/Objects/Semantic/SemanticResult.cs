using Astra.Objects.Parser;

namespace Astra.Objects.Semantic;

public class SemanticResult(ProgramNode program, List<SymbolBase> symbols)
{
    public ProgramNode Program = program;
    public List<SymbolBase> Symbols = symbols;
}