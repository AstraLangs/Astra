using Astra.Objects.Parser.Statement.Declaration;

namespace Astra.Objects.Parser;

public class ModuleNode(string name) : AstNode
{
    public string Name = name;
    public List<ImportDeclaration> Imports { get; set; } = [];
    public List<AstNode> Declarations { get; set; } = [];
}