using Astra.Objects.Enums;
using Astra.Objects.TypeSystem;

namespace Astra.Objects.Parser.Statement.Declaration;

public class FunctionDeclaration(string name, TypeBase? returnType, List<VariableDeclaration> parameters, BlockStatement body, List<ModifierKind> modifiers, List<TypeParameterType> typeParameters, SourceSpan span) : DeclarationBase(span, modifiers)
{
    public string Name = name;
    public TypeBase? ReturnType  = returnType;
    public List<VariableDeclaration> Parameters  = parameters;
    public BlockStatement Body = body;
    public List<TypeParameterType> TypeParameters = typeParameters;
}