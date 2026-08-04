namespace Astra.Objects.Statement.Declaration;

public class ImportDeclaration(string modulePath, List<ModifierKind> modifiers, SourceSpan span, string[]? imports = null) : DeclarationBase(modifiers, span)
{
    public string ModulePath = modulePath;
    public string[]? Imports = imports; }