using Astra.Objects.Compiler;
using Astra.Objects.Parser;
using Astra.Objects.Parser.Statement.Declaration;

namespace Astra.Stages;

public class AstMerger(List<List<AstNode>> asts, ConsoleLogger logger)
{
    private ProgramNode program = new() { Modules = { new ModuleNode("global") }};

    private ModuleNode currentModule = null;
    
    public ProgramNode Merge()
    {
        foreach (List<AstNode> ast in asts)
        {
            bool isNew = false;
            List<ImportDeclaration> tempImports = [];
            foreach (AstNode node  in ast)
            {
                switch (node)
                {
                    case ModuleDeclaration module:
                        currentModule = program.Modules.Find(m => m.Name == module.ModuleName);
                        if (currentModule == null)
                        {
                            currentModule = new ModuleNode(module.ModuleName);
                            isNew = true;
                        }

                        AddImports(tempImports, currentModule);
                        tempImports = [];
                        break;
                    case ImportDeclaration import:
                        if (currentModule == null)
                            tempImports.Add(import);
                        else
                            AddImports([import], currentModule);
                        break;
                    default:
                        if (currentModule == null)
                            program.Modules[0].Declarations.Add(node);
                        else
                            currentModule.Declarations.Add(node);
                        break;
                }
            }
            
            if (tempImports.Count > 0)
                AddImports(tempImports, program.Modules[0]);
            
            if (currentModule != null)
                if (isNew)
                    program.Modules.Add(currentModule);
            currentModule = null;
        }
        
        return program;
    }

    private void AddImports(List<ImportDeclaration> tempImports, ModuleNode module)
    {
        List<ImportDeclaration> imports = [];
        HashSet<string> seen = [];
        
        foreach (ImportDeclaration import in module.Imports)
            if (seen.Add(import.ModulePath))
                imports.Add(import);
        foreach (ImportDeclaration import in tempImports)
            if (seen.Add(import.ModulePath))
                imports.Add(import);
        
        module.Imports = imports;
    }
}