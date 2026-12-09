using Astra.Objects.Backend;
using Astra.Objects.Enums;
using LLVMSharp.Interop;

namespace Astra.Stages.Backend.LLVM;

public class LLVMInitializer(BackendContext context)
{
    private string triple;
    private LLVMTargetDataRef dataLayout;
    
    public void Init(out LLVMTargetMachineRef targetMachine)
    {
        switch (context.CompilerOptions.Target.Arch)
        {
            case Architecture.i386:
            case Architecture.x86_64:
            {
                LLVMSharp.Interop.LLVM.InitializeX86TargetInfo();
                LLVMSharp.Interop.LLVM.InitializeX86Target();
                LLVMSharp.Interop.LLVM.InitializeX86TargetMC();
                LLVMSharp.Interop.LLVM.InitializeX86AsmPrinter();
                LLVMSharp.Interop.LLVM.InitializeX86AsmParser();
                break;
            }
            case Architecture.Arm32:
            {
                LLVMSharp.Interop.LLVM.InitializeARMTargetInfo();
                LLVMSharp.Interop.LLVM.InitializeARMTarget();
                LLVMSharp.Interop.LLVM.InitializeARMTargetMC();
                LLVMSharp.Interop.LLVM.InitializeARMAsmPrinter();
                LLVMSharp.Interop.LLVM.InitializeARMAsmParser();
                break;
            }
            case Architecture.Arm64:
            {
                LLVMSharp.Interop.LLVM.InitializeAArch64TargetInfo();
                LLVMSharp.Interop.LLVM.InitializeAArch64Target();
                LLVMSharp.Interop.LLVM.InitializeAArch64TargetMC();
                LLVMSharp.Interop.LLVM.InitializeAArch64AsmPrinter();
                LLVMSharp.Interop.LLVM.InitializeAArch64AsmParser();
                break;
            }
        }
        
        triple = context.CompilerOptions.Target.ToLLVMTriple();
        
        LLVMTargetRef target = LLVMTargetRef.GetTargetFromTriple(triple);
        targetMachine = target.CreateTargetMachine(
            triple,
            context.CompilerOptions.Target.CPU,
            context.CompilerOptions.Target.Features,
            (LLVMCodeGenOptLevel)context.CompilerOptions.Optimization,
            LLVMRelocMode.LLVMRelocDefault,
            LLVMCodeModel.LLVMCodeModelDefault
        );

        dataLayout = targetMachine.CreateTargetDataLayout();
    }

    public void InitModule(LLVMModuleRef module)
    {
        module.Target = triple;
        
        unsafe
        {
            LLVMSharp.Interop.LLVM.SetModuleDataLayout(module, dataLayout);
        }
    }
}