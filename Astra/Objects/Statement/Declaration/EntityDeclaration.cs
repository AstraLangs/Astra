using Astra.Objects.Statement.ControlFlow;

namespace Astra.Objects.Statement.Declaration;

public class EntityDeclaration(string name, List<Parameter> parameters, BlockStatement body, SourceSpan span) : DeclarationBase(span)
{
    public string Name = name;
    public List<Parameter> Parameters  = parameters;
    public BlockStatement Body = body;
}