using System.Runtime.InteropServices;
using System.Text;
using Astra.Objects.Enums;
using Astra.Objects.Parser;
using Astra.Objects.Semantic;
using LLVMSharp.Interop;
using Architecture = Astra.Objects.Enums.Architecture;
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
        
        LLVMCodeGenerator codeGenerator = new(llvmContext, context);
        codeGenerator.Generate(modules);

        int exitCode = 0;
        
        List<BackendOutput> outputs = [];
        switch (context.CompilerOptions.Emit)
        {
            case EmitKind.IR:
                foreach (LLVMModuleContext moduleContext in modules)
                {
                    byte[] ir = Encoding.UTF8.GetBytes(moduleContext.Module.PrintToString());
                    outputs.Add(new BackendOutput(moduleContext.Node.Name, OutputLanguage.LLVMIR, ir));
                }
                break;
            case EmitKind.Bitcode:
                foreach (LLVMModuleContext moduleContext in modules)
                {
                    byte[] bitcode = LLVMNative.GetBufferBytes(LLVMNative.WriteBitcodeToMemoryBuffer(moduleContext.Module));
                    outputs.Add(new BackendOutput(moduleContext.Node.Name, OutputLanguage.LLVMBitcode, bitcode));
                }
                break;
            case EmitKind.Assembly:
                foreach (LLVMModuleContext moduleContext in modules)
                {
                    int failed = LLVMNative.TargetMachineEmitToMemoryBuffer(targetMachine, moduleContext.Module, LLVMCodeGenFileType.LLVMAssemblyFile, out IntPtr errorMessage, out LLVMMemoryBufferRef buffer);
                    exitCode = failed;
                    
                    if (failed != 0)
                    {
                        string error = Marshal.PtrToStringUTF8(errorMessage) ?? "LLVM emission failed.";

                        if (errorMessage != IntPtr.Zero)
                            LLVMNative.DisposeMessage(errorMessage);

                        context.ConsoleLogger.Report(DiagnosticSeverity.Error, $"Assembly emission failed:\n{errorMessage}");
                    }
                    
                    byte[] asm = LLVMNative.GetBufferBytes(buffer);                    
                    outputs.Add(new BackendOutput(moduleContext.Node.Name, OutputLanguage.Asm, asm));
                }
                break;
            case EmitKind.Object:
            case EmitKind.StaticLibrary:
            case EmitKind.DynamicLibrary:
            case EmitKind.Exe:
                foreach (LLVMModuleContext moduleContext in modules)
                {
                    unsafe
                    {
                        sbyte* moduleErrorSbyte = null;

                        int result = LLVMSharp.Interop.LLVM.VerifyModule(moduleContext.Module, LLVMVerifierFailureAction.LLVMReturnStatusAction, &moduleErrorSbyte);
                        exitCode = result;

                        if (result != 0)
                        {
                            string moduleError = moduleErrorSbyte != null ? Marshal.PtrToStringUTF8((IntPtr)moduleErrorSbyte) ?? "Unknown error" : "Unknown LLVM error";

                            if (moduleErrorSbyte != null)
                                LLVMNative.DisposeMessage((IntPtr)moduleErrorSbyte);

                            context.ConsoleLogger.Report(DiagnosticSeverity.Error, $"LLVM validation failed:\n{moduleError}");
                            continue;
                        }
                    }
                    
                    /*unsafe
                    {
                        LLVMPassBuilderOptionsRef options = LLVMSharp.Interop.LLVM.CreatePassBuilderOptions();
                        
                        LLVMErrorRef error = LLVMSharp.Interop.LLVM.RunPasses(
                            moduleContext.Module,
                            (sbyte*)Marshal.StringToHGlobalAnsi("default<O3>"),
                            targetMachine,
                            options
                        );
                    }*/

                    int failed = LLVMNative.TargetMachineEmitToMemoryBuffer(targetMachine, moduleContext.Module, LLVMCodeGenFileType.LLVMObjectFile, out IntPtr errorMessage, out LLVMMemoryBufferRef buffer);
                    exitCode = failed;

                    if (failed != 0)
                    {
                        string error = Marshal.PtrToStringUTF8(errorMessage) ?? "LLVM emission failed.";

                        if (errorMessage != IntPtr.Zero)
                            LLVMNative.DisposeMessage(errorMessage);

                        context.ConsoleLogger.Report(DiagnosticSeverity.Error, $"Assembly emission failed:\n{error}");
                    }
                    
                    byte[] o = LLVMNative.GetBufferBytes(buffer);
                    outputs.Add(new BackendOutput(moduleContext.Node.Name, OutputLanguage.Object, o));
                }
                break;
        }

        return new BackendResult(outputs, exitCode);
    }
}