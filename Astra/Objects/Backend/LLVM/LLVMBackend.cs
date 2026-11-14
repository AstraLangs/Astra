using System.Text;
using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Semantic;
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
        
        List<LLVMModuleContext> modules = [];
        foreach (ModuleNode moduleNode in context.SemanticResult.Program.Modules)
        {
            ModuleSymbol moduleSymbol = context.SemanticResult.Symbols.GetModule(moduleNode.Name);
            LLVMModuleRef module = llvmContext.CreateModuleWithName(moduleNode.Name);

            initializer.InitModule(module);

            modules.Add(new LLVMModuleContext(
                moduleNode,
                moduleSymbol,
                module
            ));
        }
        
        using LLVMBuilderRef builder = llvmContext.CreateBuilder();

        LLVMCodeGenerator codeGenerator = new(llvmContext, builder, context);
        codeGenerator.Generate(modules);
        
        List<BackendOutput> outputs = [];
        foreach (LLVMModuleContext moduleContext in modules)
            outputs.Add(new BackendOutput(moduleContext.Node.Name, OutputLanguage.LLVMIR, Encoding.UTF8.GetBytes(moduleContext.Module.PrintToString())));

        return new BackendResult(outputs);
    }
}