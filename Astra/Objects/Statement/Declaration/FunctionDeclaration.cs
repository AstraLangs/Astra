using System.Reflection.Metadata;
using Astra.Objects.Statement.ControlFlow;
using Astra.Objects.Types;

namespace Astra.Objects.Statement.Declaration;

public class FunctionDeclaration(string name, TypeBase returnType, List<Parameter> parameters, BlockStatement body, SourceSpan span) : DeclarationBase(span)
{
    public string Name = name;
    public TypeBase ReturnType  = returnType;
    public List<Parameter> Parameters  = parameters;
    public BlockStatement Body = body;
}