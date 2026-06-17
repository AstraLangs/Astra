using System.Reflection.Metadata;
using Astra.Objects.Statement.ControlFlow;
using Astra.Objects.Types;

namespace Astra.Objects.Statement.Declaration;

public class FunctionDeclaration(string name, TypeBase returnType, List<Parameter> parameters, BlockStatement body) : DeclarationBase
{
    public string name = name;
    public TypeBase returnType  = returnType;
    public List<Parameter> parameters  = parameters;
    public BlockStatement body = body;
}