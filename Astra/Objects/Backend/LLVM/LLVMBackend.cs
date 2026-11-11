using Astra.Objects.Enums;
using LLVMSharp.Interop;
using OperatingSystem = Astra.Objects.Enums.OperatingSystem;

namespace Astra.Objects.Backend.LLVM;

public class LLVMBackend(ConsoleLogger logger) : IBackend
{
    public BackendInfo Info { get; } = new()
    {
        BackendType = BackendType.LLVM,
        SupportedArchitectures =
        [
            Architecture.x86,
            Architecture.x86_64,
            Architecture.AArch32,
            Architecture.AArch64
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
        
        using LLVMModuleRef module = llvmContext.CreateModuleWithName("Astra");
        using LLVMBuilderRef builder = llvmContext.CreateBuilder();
        
        
    }
}