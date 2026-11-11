using Astra.Objects.Parser;
using LLVMSharp.Interop;

namespace Astra.Objects.Backend.LLVM;

public sealed class LLVMCodeGenerator(LLVMContextRef context, LLVMModuleRef module, LLVMBuilderRef builder, BackendContext backendContext, Dictionary<ModuleNode, LLVMModuleRef> modules)
{
    public void GenerateDeclarations(ModuleNode module)
    {
        
    }
    
    public void GenerateDefinitions(ModuleNode module)
    {
        
    }
}