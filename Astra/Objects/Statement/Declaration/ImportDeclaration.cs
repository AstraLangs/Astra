namespace Astra.Objects.Statement.Declaration;

public class ImportDeclaration(string modulePath, string[]? imports = null) : DeclarationBase
{
    public string modulePath = modulePath;
    public string[]? imports = imports; }