using Astra.Objects.Enums;
using Newtonsoft.Json;
using OperatingSystem = Astra.Objects.Enums.OperatingSystem;

namespace Astra.Objects.Compiler;

public class Target
{
    public OperatingSystem OS;
    public Architecture Arch;
    
    public string CPU = "generic";
    public string Features = "";
    
    public LLDWindowsSubsystem WindowsSubsystem = LLDWindowsSubsystem.Console;
    
    [JsonIgnore]
    public int IntWidth;

    public Target() {}
    
    public Target(string target)
    {
        string[] parts = target.Split("-");
        
        if (parts.Length != 2)
            throw new ArgumentException($"Invalid target '{target}'.");
        
        OS = parts[0] switch
        {
            "win" => OperatingSystem.Windows,
            "linux" => OperatingSystem.Linux,
            "mac" => OperatingSystem.Mac,
            "embedded" => OperatingSystem.Embedded,
            _ => throw new ArgumentException($"Unknown operating system '{parts[0]}'.")
        };
        
        Arch = parts[1] switch
        {
            "i686"   => Architecture.i386,
            "x86_64" => Architecture.x86_64,
            "aarch32" => Architecture.Arm32,
            "aarch64" => Architecture.Arm64,
            _ => throw new ArgumentException($"Unknown architecture '{parts[1]}'.")
        };

        IntWidth = Arch switch
        {
            Architecture.i386 => 32,
            Architecture.x86_64 => 64,
            Architecture.Arm32 => 32,
            Architecture.Arm64 => 64,
            _ => throw new ArgumentException($"Unknown architecture '{parts[1]}'."),
        };
    }
    
    public override string ToString()
    {
        string os = OS switch
        {
            OperatingSystem.Windows => "win",
            OperatingSystem.Linux => "linux",
            OperatingSystem.Mac => "mac",
            OperatingSystem.Embedded => "embedded",
            _ => throw new InvalidOperationException()
        };

        string arch = Arch switch
        {
            Architecture.i386 => "i686",
            Architecture.x86_64 => "x86_64",
            Architecture.Arm32 => "aarch32",
            Architecture.Arm64 => "aarch64",
            _ => throw new InvalidOperationException()
        };

        return $"{os}-{arch}";
    }
    
    public string ToLLVMTriple()
    {
        string arch = Arch switch
        {
            Architecture.i386 => "i686",
            Architecture.x86_64 => "x86_64",
            Architecture.Arm32 => "armv7",
            Architecture.Arm64 => "aarch64",
            _ => throw new NotSupportedException()
        };

        string vendor = OS switch
        {
            OperatingSystem.Windows => "pc",
            OperatingSystem.Linux => "unknown",
            OperatingSystem.Mac => "apple",
            OperatingSystem.Embedded => "unknown",
            _ => throw new NotSupportedException()
        };

        string system = OS switch
        {
            OperatingSystem.Windows => "windows-msvc",
            OperatingSystem.Linux => "linux-gnu",
            OperatingSystem.Mac => "darwin",
            OperatingSystem.Embedded => "unknown-unknown",
            _ => throw new NotSupportedException()
        };

        return $"{arch}-{vendor}-{system}";
    }
}