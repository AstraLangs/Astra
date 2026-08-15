using Astra.Objects.Types;

namespace Astra.Objects.Statement.Declaration;

public class InterfaceDeclaration(string name, List<AstNode> fields, List<ModifierKind> modifiers, List<TypeParameterType> typeParameters, SourceSpan span) : DeclarationBase(span, modifiers)
{
    public string Name = name;
    public List<AstNode> Fields = fields;
    public List<TypeParameterType> TypeParameters = typeParameters;
}