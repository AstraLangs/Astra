using System.Text;
using Astra.Objects.Enums;
using Astra.Objects.Parser;
using LLVMSharp.Interop;
using OperatingSystem = Astra.Objects.Enums.OperatingSystem;

namespace Astra.Objects.Backend.LLVM;

public class LLVMBackend() : IBackend
{
    public BackendInfo Info { get; } = new()
    {
        BackendType = BackendType.LLVM,
        SupportedArchitectures =
        [
            Architecture.i386,
            Architecture.x86_64,
            Architecture.Arm32,
            Architecture.Arm64
        ],
        SupportedOperatingSystems = 
        [
            OperatingSystem.Windows,
            OperatingSystem.Linux,
            OperatingSystem.Mac,
            OperatingSystem.Embedded
        ],
        SupportedOutputFormats =
        [
            EmitKind.IR,
            EmitKind.Assembly,
            EmitKind.Object,
            EmitKind.StaticLibrary,
            EmitKind.DynamicLibrary,
            EmitKind.Exe
        ]
    };

    public BackendResult Compile(BackendContext context)
    {
        using LLVMContextRef llvmContext = LLVMContextRef.Create();
        
        LLVMInitializer initializer = new(context);
        initializer.Init(out LLVMTargetMachineRef targetMachine);
        
        List<BackendOutput> outputs = new List<BackendOutput>();
        
        Dictionary<ModuleNode, LLVMModuleRef> modules = new Dictionary<ModuleNode, LLVMModuleRef>();

        foreach (ModuleNode moduleNode in context.ProgramNode.Modules)
        {
            LLVMModuleRef module = llvmContext.CreateModuleWithName(moduleNode.Name);

            initializer.InitModule(module);

            modules.Add(moduleNode, module);
        }
        
        foreach (var (moduleNode, module) in modules)
        {
            using LLVMBuilderRef builder = llvmContext.CreateBuilder();

            LLVMCodeGenerator codeGenerator = new(llvmContext, module, builder, context, modules);

            codeGenerator.GenerateDeclarations(moduleNode);
        }

        foreach (var (moduleNode, module) in modules)
        {
            using LLVMBuilderRef builder = llvmContext.CreateBuilder();

            LLVMCodeGenerator codeGenerator = new(llvmContext, module, builder, context, modules);

            codeGenerator.GenerateDefinitions(moduleNode);
        }

        return new BackendResult(outputs);
    }
}