using Astra.Objects.Statement.ControlFlow;
using Astra.Objects.Types;

namespace Astra.Objects.Statement.Declaration;

public class EntityDeclaration(string name, List<Parameter> parameters, BlockStatement body, List<ModifierKind> modifiers, List<TypeParameterType> typeParameters, SourceSpan span) : DeclarationBase(modifiers, span)
{
    public string Name = name;
    public List<Parameter> Parameters  = parameters;
    public BlockStatement Body = body;
    public List<TypeParameterType> TypeParameters = typeParameters;
}