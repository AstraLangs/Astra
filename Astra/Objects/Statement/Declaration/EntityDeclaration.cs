using Astra.Objects.Statement.ControlFlow;

namespace Astra.Objects.Statement.Declaration;

public class EntityDeclaration(string name, List<Parameter> parameters, BlockStatement body, List<ModifierKind> modifiers, SourceSpan span) : DeclarationBase(modifiers, span)
{
    public string Name = name;
    public List<Parameter> Parameters  = parameters;
    public BlockStatement Body = body;
}