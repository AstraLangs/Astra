using System.Runtime.InteropServices;
using System.Text;
using Astra.Objects.Backend;
using Astra.Objects.Backend.LLVM;
using Astra.Objects.Enums;
using Astra.Objects.Interfaces;
using Astra.Objects.Parser;
using Astra.Objects.Semantic.Symbols;
using LLVMSharp.Interop;
using Architecture = Astra.Objects.Enums.Architecture;
using OperatingSystem = Astra.Objects.Enums.OperatingSystem;

namespace Astra.Stages.Backend.LLVM;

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
    
    public LLVMBackend(BackendContext context) : this()
    {
        _context = context;
        _llvmContext = LLVMContextRef.Create();
        _initializer = new(_context);

        _initializer.Init(out LLVMTargetMachineRef targetMachine);
        _targetMachine = targetMachine;
    }
    
    private BackendContext _context;
    private LLVMContextRef _llvmContext;
    private LLVMInitializer _initializer;
    private LLVMTargetMachineRef _targetMachine;

    private List<LLVMModuleContext> modules = [];

    public int Compile()
    {
        foreach (ModuleNode moduleNode in _context.SemanticResult.Program.Modules)
        {
            ModuleSymbol moduleSymbol = _context.SemanticResult.Symbols.GetModule(moduleNode.Name);
            LLVMModuleRef module = _llvmContext.CreateModuleWithName(moduleNode.Name);

            _initializer.InitModule(module);

            modules.Add(new LLVMModuleContext(
                moduleNode,
                moduleSymbol,
                module
            ));
        }
        
        LLVMCodeGenerator codeGenerator = new(_llvmContext, _context);
        codeGenerator.Generate(modules);

        int exitCode = 0;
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

                    _context.ConsoleLogger.Report(DiagnosticSeverity.Error, $"LLVM validation failed:\n{moduleError}");
                }
            }
        }
        
        return exitCode;
    }

    public int Optimize()
    {
        int exitCode = 0;
        foreach (LLVMModuleContext moduleContext in modules)
        { 
            unsafe
            {
                LLVMPassBuilderOptionsRef options = LLVMSharp.Interop.LLVM.CreatePassBuilderOptions();
                IntPtr pipelinePtr = Marshal.StringToHGlobalAnsi($"default<{_context.CompilerOptions.Optimization}>");

                try
                {
                    LLVMErrorRef error = LLVMSharp.Interop.LLVM.RunPasses(moduleContext.Module, (sbyte*)pipelinePtr, _targetMachine, options);
                    exitCode = error.Handle.ToInt32();
                }
                finally
                {
                    Marshal.FreeHGlobal(pipelinePtr); 
                    LLVMSharp.Interop.LLVM.DisposePassBuilderOptions(options);
                }
            }
        }
        
        return exitCode;
    }

    public BackendResult Emit()
    {
        int exitCode = 0;

        List<BackendOutput> outputs = [];
        switch (_context.CompilerOptions.Emit)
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
                    int failed = LLVMNative.TargetMachineEmitToMemoryBuffer(_targetMachine, moduleContext.Module, LLVMCodeGenFileType.LLVMAssemblyFile, out IntPtr errorMessage, out LLVMMemoryBufferRef buffer);
                    exitCode = failed;
                    
                    if (failed != 0)
                    {
                        string error = Marshal.PtrToStringUTF8(errorMessage) ?? "LLVM emission failed.";

                        if (errorMessage != IntPtr.Zero)
                            LLVMNative.DisposeMessage(errorMessage);

                        _context.ConsoleLogger.Report(DiagnosticSeverity.Error, $"Assembly emission failed:\n{errorMessage}");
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
                    int failed = LLVMNative.TargetMachineEmitToMemoryBuffer(_targetMachine, moduleContext.Module, LLVMCodeGenFileType.LLVMObjectFile, out IntPtr errorMessage, out LLVMMemoryBufferRef buffer);
                    exitCode = failed;

                    if (failed != 0)
                    {
                        string error = Marshal.PtrToStringUTF8(errorMessage) ?? "LLVM emission failed.";

                        if (errorMessage != IntPtr.Zero)
                            LLVMNative.DisposeMessage(errorMessage);

                        _context.ConsoleLogger.Report(DiagnosticSeverity.Error, $"Assembly emission failed:\n{error}");
                    }
                    
                    byte[] o = LLVMNative.GetBufferBytes(buffer);
                    outputs.Add(new BackendOutput(moduleContext.Node.Name, OutputLanguage.Object, o));
                }
                break;
        }
        
        return new BackendResult(outputs, exitCode);
    }
}