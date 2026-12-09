namespace Astra.Objects.Parser.Statement.Declaration;

public class ImportDeclaration(string modulePath, SourceSpan span, string[]? imports = null) : DeclarationBase(span)
{
    public string ModulePath = modulePath;
    public string[]? Imports = imports; 
}