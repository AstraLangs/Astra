using System.Reflection.Metadata;
using Astra.Objects.Statement.ControlFlow;

namespace Astra.Objects.Statement.Declaration;

public class FunctionDeclaration(string name, object returnType, List<Parameter> parameters, BlockStatement body) : DeclarationBase
{
    string name = name;
    object returnType  = returnType;
    List<Parameter> parameters  = parameters;
    BlockStatement body = body;
}