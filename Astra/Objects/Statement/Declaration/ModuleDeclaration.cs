namespace Astra.Objects.Statement.Declaration;

public class ModuleDeclaration(string moduleName, List<ModifierKind> modifiers, SourceSpan span) : DeclarationBase(modifiers, span)
{
    public string ModuleName = moduleName;
}