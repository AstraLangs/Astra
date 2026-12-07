using Astra.Objects.Enums;
using Astra.Objects.TypeSystem;

namespace Astra.Objects.Parser.Statement.Declaration;

public class StructDeclaration(string name, List<AstNode> fields, List<ModifierKind> modifiers, List<TypeParameterType> typeParameters, SourceSpan span) : DeclarationBase(span, modifiers)
{
    public string Name = name;
    public List<AstNode> Fields = fields;
    public List<TypeParameterType> TypeParameters = typeParameters;
}