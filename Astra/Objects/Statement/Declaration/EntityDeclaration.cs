using Astra.Objects.Statement.ControlFlow;

namespace Astra.Objects.Statement.Declaration;

public class EntityDeclaration(string name, List<Parameter> parameters, BlockStatement body) : DeclarationBase
{
    public string name = name;
    public List<Parameter> parameters  = parameters;
    public BlockStatement body = body;
}