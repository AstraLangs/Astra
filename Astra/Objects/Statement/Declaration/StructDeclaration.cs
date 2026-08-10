using Astra.Objects.Types;

namespace Astra.Objects.Statement.Declaration;

public class StructDeclaration(string name, List<StructField> fields, List<ModifierKind> modifiers, List<TypeParameterType> typeParameters, SourceSpan span) : DeclarationBase(modifiers, span)
{
    public string Name = name;
    public List<StructField> Fields = fields;
    public List<TypeParameterType> TypeParameters = typeParameters;
}