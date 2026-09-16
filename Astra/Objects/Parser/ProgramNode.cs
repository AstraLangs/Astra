namespace Astra.Objects.Parser;

public class ProgramNode : AstNode
{
    public List<ModuleNode> Modules { get; } = [];
}