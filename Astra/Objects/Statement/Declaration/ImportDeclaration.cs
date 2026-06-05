namespace Astra.Objects.Statement.Declaration;

public class ImportDeclaration(string modulePath, string[]? imports = null) : DeclarationBase
{
    private string modulePath = modulePath;
    private string[]? imports = imports; }