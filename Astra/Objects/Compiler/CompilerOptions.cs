namespace Astra.Objects.Compiler;

public class CompilerOptions 
{
    public string? OutputFile;
    public string? OutputPath;

    public OptimizationLevel Optimization = OptimizationLevel.O0;
    public Target Target = new("win-x86_64");
    public EmitKind Emit = EmitKind.Exe;

    public bool Debug;
    public bool Verbose;
}

public class Target
{
    public OperatingSystem OperatingSystem;
    public Architecture Architecture;

    public Target(string target)
    {
        string[] parts = target.Split("-");
        
        if (parts.Length != 2)
            throw new ArgumentException($"Invalid target '{target}'.");
        
        OperatingSystem = parts[0] switch
        {
            "win" => OperatingSystem.Windows,
            "linux" => OperatingSystem.Linux,
            "mac" => OperatingSystem.Mac,
            "embedded" => OperatingSystem.Embedded,
            _ => throw new ArgumentException($"Unknown operating system '{parts[0]}'.")
        };
        Architecture = parts[1] switch
        {
            "x86"   => Architecture.x86,
            "x86_64" => Architecture.x86_64,
            "arm32" => Architecture.Arm32,
            "arm64" => Architecture.Arm64,
            _ => throw new ArgumentException($"Unknown architecture '{parts[1]}'.")
        };
    }
    
    public override string ToString()
    {
        string os = OperatingSystem switch
        {
            OperatingSystem.Windows => "win",
            OperatingSystem.Linux => "linux",
            OperatingSystem.Mac => "mac",
            OperatingSystem.Embedded => "embedded",
            _ => throw new InvalidOperationException()
        };

        string arch = Architecture switch
        {
            Architecture.x86 => "x86",
            Architecture.x86_64 => "x86_64",
            Architecture.Arm32 => "arm32",
            Architecture.Arm64 => "arm64",
            _ => throw new InvalidOperationException()
        };

        return $"{os}-{arch}";
    }
}

public enum Architecture : byte
{
    x86,
    x86_64,
    Arm32,
    Arm64
}

public enum OperatingSystem : byte
{
    Windows,
    Linux,
    Mac,
    Embedded
}

public enum OptimizationLevel : byte
{
    O0,
    O1,
    O2,
    O3
}

public enum EmitKind : byte
{
    Tokens,
    AST,
    Merged_AST,
    Validated_AST,
    IR,
    Assembly,
    Object,
    Exe,
}