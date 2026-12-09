namespace Astra.Objects.Parser.Statement.Declaration;

public class ModuleDeclaration(string moduleName, SourceSpan span) : DeclarationBase(span)
{
    public string ModuleName = moduleName;
}