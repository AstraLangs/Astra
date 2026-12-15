using Astra.Objects.Enums;
using Astra.Objects.TypeSystem;

namespace Astra.Objects.Parser.Statement.Declaration;

public class EntityDeclaration(string name, List<VariableDeclaration> parameters, BlockStatement body, List<ModifierKind> modifiers, List<TypeBase> inherits, List<TypeParameterType> typeParameters, SourceSpan span) : DeclarationBase(span, modifiers)
{
    public string Name = name;
    public List<VariableDeclaration> Parameters  = parameters;
    public BlockStatement Body = body;
    public List<TypeBase> Inherits = inherits;
    public List<TypeParameterType> TypeParameters = typeParameters;
}