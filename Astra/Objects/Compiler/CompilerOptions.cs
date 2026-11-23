using Astra.Objects.Enums;

namespace Astra.Objects.Compiler;

public class CompilerOptions 
{
    public string? OutputFile;
    public string? OutputPath;

    public OptimizationLevel Optimization = OptimizationLevel.O0;
    public Target Target = new("win-x86_64");
    public EmitKind Emit = EmitKind.Exe;
    
    public BackendType BackendType = BackendType.LLVM;
    public LinkerType LinkerType = LinkerType.LLD;

    public bool Debug;
    public bool Verbose;
}