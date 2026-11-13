using Astra.Objects.Parser;
using Astra.Objects.Parser.Statement.Declaration;
using Astra.Objects.Semantic;
using LLVMSharp.Interop;

namespace Astra.Objects.Backend.LLVM;

public sealed class LLVMCodeGenerator(LLVMContextRef context, LLVMModuleRef module, LLVMBuilderRef builder, BackendContext backendContext)
{
    #region Declaration Generation

    public void GenerateDeclarations(ModuleNode node, ModuleSymbol symbol)
    {
        foreach (AstNode decl in node.Declarations)
        {
            switch (decl)
            {
                case EntityDeclaration entityDecl:
                    GenerateEntityDecl(entityDecl, symbol);
                    break;
                case StructDeclaration structDecl:
                    GenerateStructDecl(structDecl, symbol);
                    break;
                case EnumDeclaration enumDecl:
                    GenerateEnumDecl(enumDecl, symbol);
                    break;
                case BitsetDeclaration bitsetDecl:
                    GenerateBitsetDecl(bitsetDecl, symbol);
                    break;
                case FunctionDeclaration functionDecl:
                    GenerateFunctionDecl(functionDecl, symbol);
                    break;
                case VariableDeclaration variableDecl:
                    GenerateVariableDecl(variableDecl, symbol);
                    break;
            }
        }
    }
    
    private void GenerateEntityDecl(EntityDeclaration entityDecl, ModuleSymbol symbol)
    {
        
    }
    
    private void GenerateStructDecl(StructDeclaration structDecl, ModuleSymbol symbol)
    {
        
    }
    
    private void GenerateEnumDecl(EnumDeclaration enumDecl, ModuleSymbol symbol)
    {
        
    }
    
    private void GenerateBitsetDecl(BitsetDeclaration bitsetDecl, ModuleSymbol symbol)
    {
        
    }

    private void GenerateFunctionDecl(FunctionDeclaration functionDecl, ModuleSymbol symbol)
    {
        
    }
    
    private void GenerateVariableDecl(VariableDeclaration variableDecl, ModuleSymbol symbol)
    {
        
    }

    #endregion
    
    #region Definition Generation

    public void GenerateDefinitions(ModuleNode node, ModuleSymbol symbol)
    {
        
    }

    #endregion
    
    #region Helpers
    
    private string GetManagedName(DeclarationBase declaration, SymbolBase symbol)
    
    #endregion
}